using StarterAssets;
using UnityEngine;

namespace BoxRecycler
{
    /// <summary>
    /// Гравитационное поле: точка в воздухе на заданной дистанции от камеры.
    /// Коробки удерживаются на ОРБИТАЛЬНОМ радиусе вокруг точки; радиус дышит по синусу
    /// в пределах [Radius-Amplitude, Radius+Amplitude] (несколько метров). Позиция задаётся
    /// АБСОЛЮТНО (point + dir*targetR), а не накоплением шага — поэтому коробки не дрейфуют
    /// за текстуры и ход строго ограничен. Движение через CmdObjectMove (телепорт по сети):
    /// на хосте плавно, у гостя возможна лёгкая дёрганность из-за RTT.
    /// </summary>
    internal class GravityWell
    {
        internal bool Enabled;            /* осцилляция активна */
        internal bool Aiming;             /* режим прицеливания: точка следует за взглядом, колёсико меняет дистанцию */
        internal float Distance = 20f;    /* дистанция точки от камеры */
        internal float Radius = 3f;       /* базовый орбитальный радиус (м) */
        internal float Amplitude = 1.5f;  /* ход радиуса ± (м) — «дыхание» ямы */
        internal float Speed = 1f;        /* частота осцилляции */
        internal bool StaticHold;         /* режим без импульсов: фиксированный радиус, без дыхания */
        internal bool AffectPlayers;      /* тянуть игроков к точке если ушли дальше радиуса */
        internal bool UseNavMesh;         /* учитывать стены: тянуть коробки по NavMesh-пути, не напрямую */

        private Vector3 _point;           /* зафиксированная точка ямы */
        private bool _hasPoint;
        private float _phase;             /* фаза синуса */
        private float _netAccum;          /* троттл сетевых апдейтов (коробки) */
        private float _playerAccum;       /* отдельный троттл пушей игроков */

        private NetworkSpawner _spawner;

        private static Texture2D _px;

        /* колёсико: менять дистанцию в режиме прицеливания */
        internal void HandleScroll(float scrollDelta)
        {
            if (!Aiming) return;
            Distance = Mathf.Clamp(Distance + scrollDelta * 2f, 3f, 60f);
        }

        /* зафиксировать точку (клик в режиме прицеливания) и запустить осцилляцию */
        internal void PlacePoint()
        {
            var cam = Camera.main;
            if (cam == null) return;
            _point = cam.transform.position + cam.transform.forward * Distance;
            _hasPoint = true;
            Aiming = false;
            Enabled = true;
            CheatActions.Log?.LogInfo($"Гравиполе: точка {_point}, орбита {Radius}±{Amplitude}м");
        }

        internal void Stop()
        {
            Enabled = false;
            Aiming = false;
        }

        /* текущая точка ямы (для визуализации зон); false если не задана */
        internal bool TryGetPoint(out Vector3 point)
        {
            point = _point;
            return _hasPoint;
        }

        /* каждый кадр из Plugin.Update */
        internal void Tick()
        {
            /* в режиме прицеливания точка едет за камерой (для визуализации) */
            if (Aiming)
            {
                var cam = Camera.main;
                if (cam != null) { _point = cam.transform.position + cam.transform.forward * Distance; _hasPoint = true; }
                return;
            }

            if (!Enabled || !_hasPoint || !Mirror.NetworkClient.active) return;

            var gd = GameData.Instance;
            if (gd == null) return;
            if (_spawner == null) _spawner = gd.GetComponent<NetworkSpawner>();
            if (_spawner == null) return;

            _phase += Time.deltaTime * Speed;

            /* игроков тянем в ОТДЕЛЬНОМ троттле ~2/с: PushPlayerFromDebtCollector шлёт Cmd
               безусловно, гейт isBeingPushed (1.5с) гасит лишь эффект — на 15/с это флуд */
            _playerAccum += Time.deltaTime;
            if (AffectPlayers && _playerAccum >= 0.5f)
            {
                _playerAccum = 0f;
                var self = FirstPersonController.Instance != null ? FirstPersonController.Instance.gameObject : null;
                foreach (var poc in CheatActions.GetPlayers())
                {
                    if (poc == null || poc.isLocalPlayer) continue;
                    if (self != null && poc.gameObject == self) continue;
                    float d = Vector3.Distance(poc.transform.position, _point);
                    if (d <= Radius + 0.5f) continue;          /* уже близко — не трогаем */
                    var pn = poc.GetComponent<PlayerNetwork>();
                    if (pn == null) continue;
                    var pd = _point - poc.transform.position; pd.y = 0.2f;
                    pn.PushPlayerFromDebtCollector(pd.normalized);
                }
            }

            /* троттл: CmdObjectMove на каждую коробку каждый кадр = сетевой флуд. Шлём ~15/сек */
            _netAccum += Time.deltaTime;
            if (_netAccum < 0.066f) return;
            _netAccum = 0f;

            /* целевой радиус: StaticHold — фиксированный (без импульсов/дыхания), иначе дышит */
            float targetR = StaticHold ? Mathf.Max(0.3f, Radius)
                                       : Mathf.Max(0.3f, Radius + Mathf.Sin(_phase) * Amplitude);
            float maxStep = 1.5f;   /* не телепортируем дальше 1.5м за тик — плавность + защита от рывка */

            int sent = 0;
            foreach (var box in CheatActions.GroundBoxes())
            {
                if (sent >= 40) break;                  /* потолок против сетевого флуда */
                var bp = box.transform.position;
                var toBox = bp - _point;
                float dist = toBox.magnitude;
                /* направление от точки к коробке; если коробка в самой точке — берём вверх */
                var dir = dist < 0.01f ? Vector3.up : toBox / dist;

                /* абсолютная целевая позиция на орбите — НЕ накопление */
                var goal = _point + dir * targetR;
                var delta = goal - bp;

                /* учёт стен: вместо прямого вектора к цели — направление по NavMesh-пути (обход стен) */
                if (UseNavMesh)
                {
                    var navDir = CheatActions.PathDir(bp, goal);
                    if (navDir.sqrMagnitude > 0.0004f)
                        delta = navDir.normalized * Mathf.Min(delta.magnitude, navDir.magnitude);
                }

                /* ограничиваем шаг за тик, чтобы не швыряло через стены */
                if (delta.magnitude > maxStep) delta = delta.normalized * maxStep;
                if (delta.sqrMagnitude < 0.0004f) continue;   /* <2см — сеть не гоняем */

                _spawner.GetMoveData(box.gameObject, bp + delta, Vector3.zero);
                sent++;
            }
        }

        /* маркер точки в OnGUI */
        internal void Draw()
        {
            if (!(Enabled || Aiming) || !_hasPoint) return;
            if (Event.current.type != EventType.Repaint) return;
            var cam = Camera.main;
            if (cam == null) return;

            var sp = cam.WorldToScreenPoint(_point);
            if (sp.z <= 0f) return;
            float x = sp.x, y = Screen.height - sp.y;

            if (_px == null) { _px = new Texture2D(1, 1); _px.SetPixel(0, 0, Color.white); _px.Apply(); }

            /* крест-маркер */
            var col = Aiming ? new Color(1f, 1f, 0.2f) : new Color(0.6f, 0.3f, 1f);
            var old = GUI.color; GUI.color = col;
            GUI.DrawTexture(new Rect(x - 8f, y - 1f, 16f, 2f), _px);
            GUI.DrawTexture(new Rect(x - 1f, y - 8f, 2f, 16f), _px);
            GUI.color = old;

            var label = Aiming ? $"яма: {Distance:0}м (колёсо ±, ЛКМ — поставить)" : "гравиполе ON";
            GUI.Label(new Rect(x + 10f, y - 8f, 220f, 20f), label);
        }
    }
}
