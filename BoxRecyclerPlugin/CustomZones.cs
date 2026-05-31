using System.Collections.Generic;
using StarterAssets;
using UnityEngine;

namespace BoxRecycler
{
    /// <summary>
    /// Пользовательские защитные зоны произвольного расположения. Игрок ставит точку по взгляду,
    /// создаётся круговая зона заданного радиуса — чужих игроков выталкивает наружу.
    /// Зоны добавляются/удаляются в рантайме, рисуются на карте (ZoneOverlay).
    /// </summary>
    internal class CustomZones
    {
        internal struct Zone { internal Vector3 Center; internal float Radius; }

        internal readonly List<Zone> Zones = new List<Zone>();
        internal bool Enabled = true;          /* выталкивание активно */
        internal float NewRadius = 4f;         /* радиус для новой зоны */
        private float _accum;

        /* добавить зону в точку взгляда (рейкаст из камеры на пол) */
        internal void AddZoneAtAim()
        {
            if (!CheatActions.TryGetAimPoint(out var p)) { CheatActions.Log?.LogWarning("камера недоступна"); return; }
            Zones.Add(new Zone { Center = p, Radius = NewRadius });
            CheatActions.Log?.LogInfo($"Зона добавлена: {p} r={NewRadius:0.0}м (всего {Zones.Count})");
        }

        internal void RemoveLast() { if (Zones.Count > 0) Zones.RemoveAt(Zones.Count - 1); }
        internal void RemoveAt(int i) { if (i >= 0 && i < Zones.Count) Zones.RemoveAt(i); }
        internal void Clear() => Zones.Clear();

        /* каждый кадр из Plugin.Update — выталкивание чужих игроков из зон (троттл 2/с) */
        internal void Tick()
        {
            if (!Enabled || Zones.Count == 0 || !Mirror.NetworkClient.active) return;
            _accum += Time.deltaTime;
            if (_accum < 0.5f) return;
            _accum = 0f;

            var self = FirstPersonController.Instance != null ? FirstPersonController.Instance.gameObject : null;
            foreach (var poc in CheatActions.GetPlayers())
            {
                if (poc == null || poc.isLocalPlayer) continue;
                if (self != null && poc.gameObject == self) continue;
                var pn = poc.GetComponent<PlayerNetwork>();
                if (pn == null) continue;

                var pos = poc.transform.position;
                foreach (var z in Zones)
                {
                    if ((pos - z.Center).sqrMagnitude > z.Radius * z.Radius) continue;
                    var dir = pos - z.Center; dir.y = 0.3f;
                    if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
                    pn.PushPlayerFromDebtCollector(dir.normalized);
                    break;   /* одного толчка из первой накрывшей зоны достаточно */
                }
            }
        }
    }
}
