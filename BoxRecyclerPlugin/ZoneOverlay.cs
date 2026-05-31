using UnityEngine;

namespace BoxRecycler
{
    /// <summary>
    /// Визуализация зон на карте: круги на полу (проекция мировых точек на экран через камеру).
    /// Гравиполе (сфера радиуса + кольцо хода), зона доставки коробок, зона панели менеджера.
    /// Рисуется из OnGUI (только Repaint). Включается тогглом ShowZones.
    /// </summary>
    internal class ZoneOverlay
    {
        internal bool ShowZones = true;
        private readonly GravityWell _gravity;
        private readonly CustomZones _custom;

        private static Texture2D _px;
        private static readonly Color ColGravity = new Color(0.6f, 0.3f, 1f);     /* фиолетовый */
        private static readonly Color ColGravityRange = new Color(0.4f, 0.5f, 1f, 0.7f);
        private static readonly Color ColDelivery = new Color(0.3f, 1f, 0.5f);     /* зелёный */
        private static readonly Color ColCustom = new Color(1f, 0.4f, 0.4f);       /* красный */

        internal ZoneOverlay(GravityWell gravity, CustomZones custom) { _gravity = gravity; _custom = custom; }

        internal void Draw()
        {
            if (!ShowZones) return;
            if (Event.current.type != EventType.Repaint) return;
            var cam = Camera.main;
            if (cam == null) return;
            if (_px == null) { _px = new Texture2D(1, 1); _px.SetPixel(0, 0, Color.white); _px.Apply(); }

            /* зона доставки коробок */
            if (CheatActions.DeliveryZoneEnabled && CheatActions.TryDeliveryCenter(out var dc))
                DrawGroundCircle(cam, dc, CheatActions.DeliveryZoneRadius, ColDelivery, "Доставка коробок");

            /* пользовательские зоны */
            if (_custom != null)
            {
                int idx = 0;
                foreach (var z in _custom.Zones)
                    DrawGroundCircle(cam, z.Center, z.Radius, ColCustom, $"Зона {++idx}");
            }

            /* гравиполе: внутренний/внешний радиус хода + центр */
            if (_gravity != null && (_gravity.Enabled || _gravity.Aiming) && _gravity.TryGetPoint(out var gp))
            {
                float rMin = Mathf.Max(0.3f, _gravity.Radius - _gravity.Amplitude);
                float rMax = _gravity.Radius + _gravity.Amplitude;
                DrawSphereRing(cam, gp, rMin, ColGravityRange, null);
                DrawSphereRing(cam, gp, rMax, ColGravity, $"Гравиполе {_gravity.Radius:0.0}±{_gravity.Amplitude:0.0}м");
            }
        }

        /* круг на полу (горизонтальный, y фиксирован) */
        private void DrawGroundCircle(Camera cam, Vector3 center, float radius, Color col, string label)
        {
            const int seg = 36;
            Vector3? prev = null;
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                var world = center + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
                var sp = cam.WorldToScreenPoint(world);
                if (sp.z <= 0f) { prev = null; continue; }
                var cur = new Vector3(sp.x, Screen.height - sp.y, 0f);
                if (prev.HasValue) DrawLine(prev.Value, cur, col, 2f);
                prev = cur;
            }
            DrawLabel(cam, center, col, label);
        }

        /* кольцо сферы вокруг точки (вертикальная проекция — для воздушной ямы) */
        private void DrawSphereRing(Camera cam, Vector3 center, float radius, Color col, string label)
        {
            /* рисуем два кольца: горизонтальное и вертикальное, чтобы читалась сфера */
            DrawRingPlane(cam, center, radius, col, true);
            DrawRingPlane(cam, center, radius, col, false);
            if (label != null) DrawLabel(cam, center, col, label);
        }

        private void DrawRingPlane(Camera cam, Vector3 center, float radius, Color col, bool horizontal)
        {
            const int seg = 32;
            Vector3? prev = null;
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                var off = horizontal
                    ? new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius)
                    : new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f);
                var sp = cam.WorldToScreenPoint(center + off);
                if (sp.z <= 0f) { prev = null; continue; }
                var cur = new Vector3(sp.x, Screen.height - sp.y, 0f);
                if (prev.HasValue) DrawLine(prev.Value, cur, col, 1.5f);
                prev = cur;
            }
        }

        private void DrawLabel(Camera cam, Vector3 world, Color col, string text)
        {
            var sp = cam.WorldToScreenPoint(world);
            if (sp.z <= 0f) return;
            var prev = GUI.color; GUI.color = col;
            GUI.Label(new Rect(sp.x - 60f, Screen.height - sp.y - 10f, 160f, 20f), text);
            GUI.color = prev;
        }

        /* отрезок между двумя экранными точками (поворот текстуры-пикселя) */
        private static void DrawLine(Vector3 a, Vector3 b, Color col, float width)
        {
            var d = b - a;
            float len = d.magnitude;
            if (len < 0.01f) return;
            float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;

            var prevC = GUI.color; var prevM = GUI.matrix;
            GUI.color = col;
            GUIUtility.RotateAroundPivot(ang, a);
            GUI.DrawTexture(new Rect(a.x, a.y - width / 2f, len, width), _px);
            GUI.matrix = prevM;
            GUI.color = prevC;
        }
    }
}
