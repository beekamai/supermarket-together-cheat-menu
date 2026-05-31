using UnityEngine;

namespace BoxRecycler
{
    /// <summary>
    /// Панель игроков в правом верхнем углу: ники + кнопка открытия Steam-профиля в браузере.
    /// В самой игре список профилей хоста закрыт — это своя замена.
    /// Тоггл Visible; рисуется из OnGUI независимо от главного меню.
    /// </summary>
    internal class PlayerListPanel
    {
        internal bool Visible;

        private Rect _window = new Rect(0, 10, 250, 80);
        private bool _placed;
        private static GUIStyle _title;

        internal void Draw()
        {
            if (!Visible) return;
            /* первый показ — прижать к правому верху; дальше окно перетаскивается (GUI.DragWindow) */
            if (!_placed) { _window.x = Screen.width - 260f; _placed = true; }

            int count = CheatActions.GetPlayers().Count;
            _window.height = Mathf.Max(86f, 60f + count * 26f);
            _window = GUI.Window(0xB0CF, _window, DrawWindow, "👥 Игроки (Steam)");
        }

        /* строка статуса сети: цвет + текст по состоянию Mirror/реконнекта */
        private static void DrawStatus()
        {
            string text; Color col;
            if (AutoReconnectPatch.Status == AutoReconnectPatch.State.Reconnecting)
            { text = "● Переподключение…"; col = new Color(1f, 0.8f, 0.2f); }
            else if (AutoReconnectPatch.Status == AutoReconnectPatch.State.Restoring)
            { text = "● Вход в игру…"; col = new Color(1f, 0.8f, 0.2f); }
            else if (AutoReconnectPatch.Status == AutoReconnectPatch.State.Failed)
            { text = "● Реконнект не удался"; col = new Color(1f, 0.3f, 0.3f); }
            else if (Mirror.NetworkClient.localPlayer != null)
            { text = "● В игре"; col = new Color(0.3f, 1f, 0.4f); }
            else if (Mirror.NetworkClient.isConnected)
            { text = "● Подключён, ждём спавн"; col = new Color(0.6f, 1f, 0.6f); }
            else if (Mirror.NetworkClient.active)
            { text = "● Подключение…"; col = new Color(1f, 0.8f, 0.2f); }
            else
            { text = "● Отключён"; col = new Color(1f, 0.3f, 0.3f); }

            var prev = GUI.color; GUI.color = col;
            GUILayout.Label($"<b>{text}</b>", _statusStyle ?? (_statusStyle = MakeStatusStyle()));
            GUI.color = prev;
        }

        private static GUIStyle _statusStyle;
        private static GUIStyle MakeStatusStyle()
            => new GUIStyle(GUI.skin.label) { fontSize = 11, richText = true };

        private void DrawWindow(int id)
        {
            if (_title == null)
                _title = new GUIStyle(GUI.skin.label) { fontSize = 11 };

            GUILayout.Space(2);
            DrawStatus();
            GUILayout.Space(2);
            var players = CheatActions.GetPlayers();
            if (players.Count == 0)
            {
                GUILayout.Label("нет игроков", _title);
            }
            else
            {
                foreach (var poc in players)
                {
                    if (poc == null) continue;
                    GUILayout.BeginHorizontal();
                    string name = string.IsNullOrEmpty(poc.PlayerName) ? $"id{poc.ConnectionID}" : poc.PlayerName;
                    bool me = poc.isLocalPlayer;
                    GUILayout.Label(me ? $"{name} (ты)" : name, _title, GUILayout.Width(150));
                    /* кнопка только при валидном SteamID */
                    if (poc.PlayerSteamID != 0 && GUILayout.Button("Steam", GUILayout.Width(70)))
                    {
                        try { Application.OpenURL($"https://steamcommunity.com/profiles/{poc.PlayerSteamID}"); }
                        catch (System.Exception e) { CheatActions.Log?.LogWarning($"OpenURL: {e.Message}"); }
                    }
                    GUILayout.EndHorizontal();
                }
            }
            GUI.DragWindow(new Rect(0, 0, 10000, 20));
        }
    }
}
