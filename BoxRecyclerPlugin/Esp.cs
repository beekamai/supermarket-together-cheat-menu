using System.Collections.Generic;
using UnityEngine;

namespace BoxRecycler
{
    /// <summary>
    /// ESP-оверлей: проецирует мировые позиции сущностей на экран и рисует подписи + дистанцию.
    /// Категории включаются независимо. Рисуется из OnGUI (CheatMenu вызывает Esp.Draw).
    /// Только чтение позиций — ничего не шлёт по сети.
    /// </summary>
    internal class Esp
    {
        internal bool Enabled;
        internal bool ShowThieves = true;
        internal bool ShowCustomers;
        internal bool ShowPlayers = true;
        internal bool ShowDropped = true;
        internal bool ShowBoxes;
        internal float MaxDistance = 80f;

        private static GUIStyle _label;
        private static Texture2D _px;

        private static readonly Color ColThief = new Color(1f, 0.2f, 0.2f);
        private static readonly Color ColCustomer = new Color(0.7f, 0.7f, 1f);
        private static readonly Color ColPlayer = new Color(0.2f, 1f, 0.4f);
        private static readonly Color ColDropped = new Color(1f, 0.85f, 0.2f);
        private static readonly Color ColBox = new Color(0.6f, 0.4f, 0.2f);

        internal void Draw()
        {
            if (!Enabled) return;
            /* OnGUI вызывается дважды за кадр (Layout+Repaint) + на события мыши;
               ESP только читает позиции и рисует — достаточно Repaint, режем лишнюю работу */
            if (Event.current.type != EventType.Repaint) return;
            var cam = Camera.main;
            if (cam == null) return;

            EnsureStyle();

            if (ShowThieves || ShowCustomers) DrawNpcs(cam);
            if (ShowPlayers) DrawPlayers(cam);
            if (ShowDropped) DrawDropped(cam);
            if (ShowBoxes) DrawBoxes(cam);
        }

        private void DrawNpcs(Camera cam)
        {
            var npc = NPC_Manager.Instance;
            if (npc == null || npc.customersnpcParentOBJ == null) return;
            var parent = npc.customersnpcParentOBJ.transform;
            for (int i = 0; i < parent.childCount; i++)
            {
                var info = parent.GetChild(i).GetComponent<NPC_Info>();
                if (info == null) continue;
                bool thief = CheatActions.IsThief(info);   /* у гостя isAThief недостоверен — IsThief смотрит и ThiefCanvas */
                if (thief && !ShowThieves) continue;
                if (!thief && !ShowCustomers) continue;

                var pos = info.transform.position;
                string tag = thief ? $"ВОР [{info.thiefProductsNumber}]" : "покупатель";
                Mark(cam, pos, tag, thief ? ColThief : ColCustomer);
            }
        }

        private void DrawPlayers(Camera cam)
        {
            foreach (var poc in CheatActions.GetPlayers())
            {
                if (poc == null || poc.isLocalPlayer) continue;
                Mark(cam, poc.transform.position + Vector3.up * 1.2f, poc.PlayerName, ColPlayer);
            }
        }

        private void DrawDropped(Camera cam)
        {
            var drops = UnityEngine.Object.FindObjectsOfType<StolenProductSpawn>();
            foreach (var d in drops)
                Mark(cam, d.transform.position, $"${d.productCarryingPrice:0.#}", ColDropped);
        }

        private void DrawBoxes(Camera cam)
        {
            var npc = NPC_Manager.Instance;
            if (npc == null || npc.boxesOBJ == null) return;
            var parent = npc.boxesOBJ.transform;
            for (int i = 0; i < parent.childCount; i++)
            {
                var box = parent.GetChild(i).GetComponent<BoxData>();
                if (box == null) continue;
                string tag = box.numberOfProducts == 0 ? "коробка(пустая)" : $"коробка x{box.numberOfProducts}";
                Mark(cam, box.transform.position, tag, ColBox);
            }
        }

        private void Mark(Camera cam, Vector3 world, string text, Color color)
        {
            float dist = Vector3.Distance(cam.transform.position, world);
            if (dist > MaxDistance) return;

            var sp = cam.WorldToScreenPoint(world);
            if (sp.z <= 0f) return;                       /* за спиной */

            float x = sp.x;
            float y = Screen.height - sp.y;               /* GUI Y инвертирован */

            /* маркер-точка */
            DrawBox(x - 2f, y - 2f, 4f, 4f, color);

            /* подпись с дистанцией */
            _label.normal.textColor = color;
            string s = $"{text}  {dist:0}m";
            var size = _label.CalcSize(new GUIContent(s));
            GUI.Label(new Rect(x - size.x / 2f, y + 4f, size.x + 4f, size.y), s, _label);
        }

        private static void DrawBox(float x, float y, float w, float h, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(new Rect(x, y, w, h), _px);
            GUI.color = old;
        }

        private static void EnsureStyle()
        {
            if (_label == null)
            {
                _label = new GUIStyle(GUI.skin.label) { fontSize = 11, alignment = TextAnchor.UpperCenter };
                _label.normal.background = null;
            }
            if (_px == null)
            {
                _px = new Texture2D(1, 1);
                _px.SetPixel(0, 0, Color.white);
                _px.Apply();
            }
        }
    }
}
