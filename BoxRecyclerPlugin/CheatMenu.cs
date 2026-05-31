using UnityEngine;

namespace BoxRecycler
{
    /// <summary>
    /// IMGUI чит-меню. Рисуется только когда Visible == true.
    /// Хост-онли элементы блокируются у гостя (CheatActions.IsHost).
    /// </summary>
    internal class CheatMenu
    {
        internal bool Visible;
        private readonly PlayerMods _player;
        private readonly Esp _esp;
        private readonly HotkeyManager _hotkeys;
        private readonly GravityWell _gravity;
        private readonly PlayerListPanel _playerList;
        private readonly ZoneOverlay _zones;
        private readonly CustomZones _customZones;

        private Rect _window = new Rect(40, 40, 440, 600);
        private int _tab;
        private readonly string[] _tabs = { "Деньги", "Магазин", "Игрок", "Хаос", "ESP", "Хост", "Бинды" };

        private Vector2 _scroll;

        /* поля ввода */
        private string _fundsAmount = "100000";
        private string _setFunds = "1000000";
        private string _priceMult = "5";
        private string _fpAmount = "10";
        private float _empSpeed = 5f;
        private float _checkoutMult = 3f;
        private string _maxCustomers = "20";

        /* публичные обёртки для персиста через SettingsStore */
        internal string FundsAmount { get => _fundsAmount; set => _fundsAmount = value; }
        internal string SetFundsField { get => _setFunds; set => _setFunds = value; }
        internal string PriceMult { get => _priceMult; set => _priceMult = value; }
        internal string FpAmount { get => _fpAmount; set => _fpAmount = value; }
        internal float EmpSpeed { get => _empSpeed; set => _empSpeed = value; }
        internal float CheckoutMult { get => _checkoutMult; set => _checkoutMult = value; }
        internal string MaxCustomers { get => _maxCustomers; set => _maxCustomers = value; }

        private static GUIStyle _hostTag;

        internal CheatMenu(PlayerMods player, Esp esp, HotkeyManager hotkeys, GravityWell gravity, PlayerListPanel playerList, ZoneOverlay zones, CustomZones customZones)
        {
            _player = player;
            _esp = esp;
            _hotkeys = hotkeys;
            _gravity = gravity;
            _playerList = playerList;
            _zones = zones;
            _customZones = customZones;
        }

        internal void Draw()
        {
            if (!Visible) return;

            if (_hostTag == null)
            {
                _hostTag = new GUIStyle(GUI.skin.label) { fontSize = 10 };
                _hostTag.normal.textColor = new Color(1f, 0.6f, 0.2f);
            }

            _window = GUI.Window(0xB0CE, _window, DrawWindow, "🛒 Supermarket Cheat Menu  (F1)");
        }

        private void DrawWindow(int id)
        {
            GUILayout.Space(4);

            /* статус-строка */
            string role = CheatActions.IsHost ? "HOST" : "CLIENT";
            GUILayout.Label($"Роль: <b>{role}</b>   Баланс: <b>${CheatActions.CurrentFunds:0.##}</b>", RichLabel());

            _tab = GUILayout.Toolbar(_tab, _tabs);
            GUILayout.Space(6);

            _scroll = GUILayout.BeginScrollView(_scroll);
            switch (_tab)
            {
                case 0: TabMoney(); break;
                case 1: TabShop(); break;
                case 2: TabPlayer(); break;
                case 3: TabChaos(); break;
                case 4: TabEsp(); break;
                case 5: TabHost(); break;
                case 6: TabBinds(); break;
            }
            GUILayout.EndScrollView();

            GUILayout.FlexibleSpace();
            GUILayout.Label("F1 меню · вкладка «Бинды» — назначить клавиши", _hostTag);

            GUI.DragWindow(new Rect(0, 0, 10000, 22));
        }

        /* ---------- Деньги ---------- */

        private void TabMoney()
        {
            GUILayout.Label("Быстрое начисление:");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("+1K")) Run(() => CheatActions.AddFunds(1_000));
            if (GUILayout.Button("+10K")) Run(() => CheatActions.AddFunds(10_000));
            if (GUILayout.Button("+100K")) Run(() => CheatActions.AddFunds(100_000));
            if (GUILayout.Button("+1M")) Run(() => CheatActions.AddFunds(1_000_000));
            GUILayout.EndHorizontal();

            GUILayout.Space(8);
            GUILayout.Label("Добавить произвольную сумму:");
            GUILayout.BeginHorizontal();
            _fundsAmount = GUILayout.TextField(_fundsAmount, GUILayout.Width(140));
            if (GUILayout.Button("Добавить") && ParseFloat(_fundsAmount, out var add))
                Run(() => CheatActions.AddFunds(add));
            GUILayout.EndHorizontal();

            GUILayout.Space(8);
            GUILayout.Label("Выставить точный баланс:");
            GUILayout.BeginHorizontal();
            _setFunds = GUILayout.TextField(_setFunds, GUILayout.Width(140));
            if (GUILayout.Button("Установить") && ParseFloat(_setFunds, out var set))
                Run(() => CheatActions.SetFunds(set));
            GUILayout.EndHorizontal();
        }

        /* ---------- Магазин ---------- */

        private void TabShop()
        {
            Header("🔓 Прокачка");
            BeginBox();
            if (GUILayout.Button("Разблокировать все франшизы (тиры товаров)"))
                Run(CheatActions.UnlockAllFranchises);
            if (GUILayout.Button("Купить все перки (бесплатно)"))
                Run(CheatActions.UnlockAllPerks);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Очки франшизы:", GUILayout.Width(110));
            _fpAmount = GUILayout.TextField(_fpAmount, GUILayout.Width(60));
            if (GUILayout.Button("Выдать") && int.TryParse(_fpAmount, out var fp))
                Run(() => CheatActions.GiveFranchisePointsSmart(fp));
            GUILayout.EndHorizontal();
            Hint("host — мгновенно; гость — набираются через деньги (баланс возвращается)");
            EndBox();

            Header("💲 Цены");
            BeginBox();
            GUILayout.BeginHorizontal();
            GUILayout.Label("Множитель ×", GUILayout.Width(90));
            _priceMult = GUILayout.TextField(_priceMult, GUILayout.Width(60));
            if (GUILayout.Button("Применить") && ParseFloat(_priceMult, out var m))
                Run(() => CheatActions.MultiplyPrices(m));
            GUILayout.EndHorizontal();
            Hint("от рыночной цены; слишком дорого — покупатели не берут");
            EndBox();

            Header("🏗️ Магазин");
            BeginBox();
            if (GUILayout.Button("Авторасширение территории (space + storage + addon)"))
                Run(CheatActions.ExpandEverything);
            if (GUILayout.Button("Заполнить все полки назначенным товаром"))
                Run(CheatActions.RefillAssignedShelves);
            if (GUILayout.Button("Разложить новый товар (из коробок на пустые полки)"))
                Run(CheatActions.RefillNewProducts);
            Hint("1-я — пополняет ряды с уже назначенным товаром; 2-я — кладёт на пустые полки товар из коробок, которого ещё нет");
            EndBox();

            Header("🔨 Снос");
            BeginBox();
            if (GUILayout.Button("Снести все ломаемые стены"))
                Run(CheatActions.DemolishAllWalls);
            Hint("снос стен стоит денег (нехватка = пропуск). Очистка обломков/мусора — во вкладке Хаос");
            EndBox();

            Header("👥 Прочее");
            BeginBox();
            _playerList.Visible = GUILayout.Toggle(_playerList.Visible, " Панель игроков (Steam-профили, справа сверху)");
            EndBox();
        }

        /* ---------- Игрок ---------- */

        private void TabPlayer()
        {
            _player.SpeedEnabled = GUILayout.Toggle(_player.SpeedEnabled, " Speedhack");
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Множитель: {_player.SpeedMultiplier:0.0}x", GUILayout.Width(120));
            _player.SpeedMultiplier = GUILayout.HorizontalSlider(_player.SpeedMultiplier, 1f, 10f);
            GUILayout.EndHorizontal();

            GUILayout.Space(10);
            _player.NoclipEnabled = GUILayout.Toggle(_player.NoclipEnabled, " Noclip (сквозь стены)");
            _player.FlyEnabled = GUILayout.Toggle(_player.FlyEnabled, " Полёт (Space/Ctrl — вверх/вниз)");
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Скорость: {_player.FlySpeed:0}", GUILayout.Width(120));
            _player.FlySpeed = GUILayout.HorizontalSlider(_player.FlySpeed, 4f, 40f);
            GUILayout.EndHorizontal();
            GUILayout.Label("<size=10>WASD — движение, Shift — ускорение</size>", RichLabel());

            GUILayout.Space(10);
            if (GUILayout.Button("📍 Телепорт к точке взгляда (F6)"))
                Run(() => CheatActions.TeleportSelfToAim());
        }

        /* ---------- Хаос ---------- */

        private void TabChaos()
        {
            Header("📦 Коробки");
            BeginBox();
            InfiniteBoxPatch.Enabled = GUILayout.Toggle(InfiniteBoxPatch.Enabled, " Бесконечная коробка (товар не кончается)");
            if (GUILayout.Button("Переработать все пустые коробки (F8)"))
                Run(CheatActions.RecycleEmptyBoxes);
            if (GUILayout.Button("Телепорт коробок к точке взгляда"))
                Run(CheatActions.TeleportBoxesToAim);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Режим:", GUILayout.Width(55));
            int mode = (int)CheatActions.BoxMode;
            mode = GUILayout.Toolbar(mode, new[] { "Разброс", "Точно", "Штабель" });
            CheatActions.BoxMode = (CheatActions.BoxTpMode)mode;
            GUILayout.EndHorizontal();
            Hint("штабель — группирует по типу товара, башни до 6 в высоту. ТП берёт коробки с пола (склад хранит товар в стеллажах, не коробками)");
            EndBox();

            Header("🌀 Гравитационное поле");
            BeginBox();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(_gravity.Aiming ? "Прицеливание… (ЛКМ — поставить)" : "Прицелиться (точка в воздухе)"))
                _gravity.Aiming = !_gravity.Aiming;
            if (GUILayout.Button("Стоп", GUILayout.Width(60)))
                _gravity.Stop();
            GUILayout.EndHorizontal();
            GUILayout.Label($"Дистанция: {_gravity.Distance:0}м (колёсико при прицеливании)");
            Slider($"Радиус: {_gravity.Radius:0.0}м", ref _gravity.Radius, 0.5f, 6f);
            _gravity.StaticHold = GUILayout.Toggle(_gravity.StaticHold, " Статично (без импульсов/дыхания)");
            if (!_gravity.StaticHold)
            {
                Slider($"Ход ±{_gravity.Amplitude:0.0}м", ref _gravity.Amplitude, 0f, 4f);
                Slider($"Частота: {_gravity.Speed:0.0}", ref _gravity.Speed, 0.2f, 4f);
            }
            _gravity.AffectPlayers = GUILayout.Toggle(_gravity.AffectPlayers, " Тянуть игроков к точке");
            _gravity.UseNavMesh = GUILayout.Toggle(_gravity.UseNavMesh, " Учитывать стены (NavMesh-путь)");
            EndBox();

            Header("🧹 Воры и товары");
            BeginBox();
            if (GUILayout.Button("Выбить награбленное из воров"))
                Run(CheatActions.MakeThievesDropLoot);
            if (GUILayout.Button("Собрать все упавшие товары (F9)"))
                Run(CheatActions.CollectDroppedProducts);
            if (GUILayout.Button("Выбить и сразу собрать всё"))
                Run(() => { CheatActions.MakeThievesDropLoot(); CheatActions.CollectDroppedProducts(); });
            if (GUILayout.Button("💵 Автопробив касс (пробить + оплата)"))
                Run(CheatActions.AutoCheckout);
            EndBox();

            Header("💥 Толчок");
            BeginBox();
            if (GUILayout.Button("Толкнуть ВСЕХ (NPC + игроки)"))
                Run(() => CheatActions.PushEveryone(14f));
            bool ak = GUILayout.Toggle(CheatActions.AutoKnockEnabled, " Автокнок (непрерывно толкать игроков)");
            if (ak != CheatActions.AutoKnockEnabled)
                Run(CheatActions.ToggleAutoKnock);
            EndBox();

            Header("🗑️ Очистка");
            BeginBox();
            if (GUILayout.Button("Убрать весь мусор"))
                Run(CheatActions.ClearAllTrash);
            if (GUILayout.Button("Расчистить все завалы/обломки"))
                Run(CheatActions.ClearAllDebris);
            EndBox();

            Header("🛡️ Защитные зоны");
            BeginBox();
            CheatActions.DeliveryZoneEnabled = GUILayout.Toggle(CheatActions.DeliveryZoneEnabled, " Зона доставки коробок");
            Slider($"Радиус: {CheatActions.DeliveryZoneRadius:0.0}м", ref CheatActions.DeliveryZoneRadius, 2f, 12f);
            _zones.ShowZones = GUILayout.Toggle(_zones.ShowZones, " 👁 Показывать зоны на карте");
            EndBox();

            Header("🚧 Свои зоны (запрет входа)");
            BeginBox();
            _customZones.Enabled = GUILayout.Toggle(_customZones.Enabled, " Выталкивать из своих зон");
            Slider($"Радиус новой: {_customZones.NewRadius:0.0}м", ref _customZones.NewRadius, 1.5f, 12f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("➕ Добавить (точка взгляда)"))
                Run(_customZones.AddZoneAtAim);
            if (GUILayout.Button("Удалить посл.", GUILayout.Width(110)))
                _customZones.RemoveLast();
            GUILayout.EndHorizontal();
            if (_customZones.Zones.Count > 0)
            {
                GUILayout.Label($"Зон: {_customZones.Zones.Count}");
                if (GUILayout.Button("Очистить все зоны"))
                    _customZones.Clear();
            }
            Hint("наведись на пол и «Добавить» — круг запрета; чужих выталкивает наружу");
            EndBox();
        }

        /* ---------- Хост ---------- */

        private void TabHost()
        {
            bool host = CheatActions.IsHost;
            if (!host)
                GUILayout.Label("<color=#ff6633>Серые кнопки доступны только хосту. Толчок/Гон работают всегда.</color>", RichLabel());

            /* host-настройки магазина — видны всем, активны только хосту */
            GUI.enabled = host;
            try
            {
                if (GUILayout.Button("⏭️ Завершить день"))
                    Run(CheatActions.EndDay);

                GUILayout.Space(8);
                GUILayout.Label($"Скорость сотрудников: {_empSpeed:0.0}");
                _empSpeed = GUILayout.HorizontalSlider(_empSpeed, 0f, 10f);
                if (GUILayout.Button("Применить скорость сотрудников"))
                    Run(() => CheatActions.SetEmployeeSpeed(_empSpeed));

                GUILayout.Space(8);
                GUILayout.Label($"Множитель денег на кассе: {_checkoutMult:0.0}x");
                _checkoutMult = GUILayout.HorizontalSlider(_checkoutMult, 1f, 10f);
                if (GUILayout.Button("Применить множитель кассы"))
                    Run(() => CheatActions.SetCheckoutMoney(_checkoutMult));

                GUILayout.Space(8);
                GUILayout.Label("Макс. покупателей одновременно:");
                GUILayout.BeginHorizontal();
                _maxCustomers = GUILayout.TextField(_maxCustomers, GUILayout.Width(80));
                if (GUILayout.Button("Установить") && int.TryParse(_maxCustomers, out var mc))
                    Run(() => CheatActions.SetMaxCustomers(mc));
                GUILayout.EndHorizontal();
            }
            finally
            {
                GUI.enabled = true;
            }

            /* управление игроками — блок всегда активен; host-only кнопки лочатся индивидуально */
            GUILayout.Space(12);
            GUILayout.Label("<b>Управление игроками:</b>", RichLabel());
            GUILayout.Label("<size=10>Кик/Тюрьма/ТП — только host. Гнать→взгляд — работает у гостя (толчком).</size>", RichLabel());
            var players = new System.Collections.Generic.List<PlayerObjectController>(CheatActions.GetPlayers());
            int shown = 0;
            foreach (var poc in players)
            {
                if (poc == null) continue;
                bool isMe = poc.isLocalPlayer;
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{poc.PlayerName}{(isMe ? " (ты)" : "")}", GUILayout.Width(140));
                if (!isMe && poc.ConnectionID != 0)
                {
                    /* host-only кнопки */
                    GUI.enabled = host;
                    if (GUILayout.Button("Кик", GUILayout.Width(45)))
                        Run(() => CheatActions.KickPlayer(poc));
                    if (GUILayout.Button("Тюрьма", GUILayout.Width(65)))
                        Run(() => CheatActions.JailPlayer(poc));
                    if (GUILayout.Button("ТП", GUILayout.Width(35)))
                        Run(() => CheatActions.TeleportPlayerToAim(poc));
                    /* гостевые — всегда активны */
                    GUI.enabled = true;
                    if (GUILayout.Button("Гнать→взгляд", GUILayout.Width(105)))
                        Run(() => CheatActions.CoroutineRunner?.Invoke(CheatActions.DragPlayerToAimRoutine(poc)));
                }
                GUILayout.EndHorizontal();
                shown++;
            }
            if (shown == 0) GUILayout.Label("<size=10>игроков не найдено</size>", RichLabel());

            GUI.enabled = true;   /* цикл мог оставить enabled=host */
            GUILayout.Space(10);
            if (GUILayout.Button("🐂 Гнать ближайшего NPC к точке взгляда"))
                Run(CheatActions.DragNearestNpcToAim);
            if (GUILayout.Button("🏃 Гнать ближайшего игрока к точке взгляда"))
                Run(CheatActions.DragNearestPlayerToAim);

            GUILayout.Space(12);
            AutoReconnectPatch.Enabled = GUILayout.Toggle(AutoReconnectPatch.Enabled,
                " 🔄 Авто-реконнект (вернуться в лобби после кика)");
            AutoReconnectPatch.RestorePosition = GUILayout.Toggle(AutoReconnectPatch.RestorePosition,
                " ↩ Вернуть на место (а не на спавн)");
            GUILayout.Label("<size=10>при кике хостом сразу переподключается к тому же лобби, без выхода в меню</size>", RichLabel());
        }

        /* ---------- ESP ---------- */

        private void TabEsp()
        {
            _esp.Enabled = GUILayout.Toggle(_esp.Enabled, " <b>ESP включён</b>");
            GUILayout.Space(8);
            _esp.ShowThieves = GUILayout.Toggle(_esp.ShowThieves, " Воры (красные)");
            _esp.ShowCustomers = GUILayout.Toggle(_esp.ShowCustomers, " Покупатели (синие)");
            _esp.ShowPlayers = GUILayout.Toggle(_esp.ShowPlayers, " Игроки (зелёные)");
            _esp.ShowDropped = GUILayout.Toggle(_esp.ShowDropped, " Упавшие товары (жёлтые)");
            _esp.ShowBoxes = GUILayout.Toggle(_esp.ShowBoxes, " Коробки (коричневые)");

            GUILayout.Space(10);
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Дистанция: {_esp.MaxDistance:0}m", GUILayout.Width(140));
            _esp.MaxDistance = GUILayout.HorizontalSlider(_esp.MaxDistance, 20f, 200f);
            GUILayout.EndHorizontal();
        }

        /* ---------- Бинды ---------- */

        private void TabBinds()
        {
            Header("⌨️ Назначение клавиш");
            Hint("нажми «Бинд», затем клавишу. Esc — отмена. В чате (T) бинды не срабатывают.");

            if (_hotkeys.Rebinding != null)
            {
                BeginBox();
                GUILayout.Label($"<color=#33ff66>Жми клавишу для «{_hotkeys.Rebinding.Label}»…  (Esc — отмена)</color>", RichLabel());
                EndBox();
            }

            GUILayout.Space(4);
            BeginBox();
            foreach (var hk in _hotkeys.Hotkeys)
            {
                bool capturing = _hotkeys.Rebinding == hk;
                GUILayout.BeginHorizontal();
                GUILayout.Label(hk.Label, GUILayout.Width(210));
                string keyText = capturing ? "<color=#33ff66>‹жди›</color>" : (hk.Key == KeyCode.None ? "<color=#888888>—</color>" : $"<b>{hk.Key}</b>");
                GUILayout.Label(keyText, RichLabel(), GUILayout.Width(95));
                if (GUILayout.Button("Бинд", GUILayout.Width(60)))
                    _hotkeys.StartRebind(hk);
                if (GUILayout.Button("✕", GUILayout.Width(28)))
                    _hotkeys.ClearKey(hk);
                GUILayout.EndHorizontal();
            }
            EndBox();
        }

        /* Безопасный запуск обработчика кнопки: исключение не должно рвать IMGUI layout */
        private static void Run(System.Action action)
        {
            try { action(); }
            catch (System.Exception e) { Debug.LogError($"[CheatMenu] действие упало: {e}"); }
        }

        /* Парсит число с точкой ИЛИ запятой (ввод '1.5', игра/локаль ждёт ','). */
        private static bool ParseFloat(string s, out float value)
        {
            return float.TryParse(
                (s ?? "").Replace(',', '.'),
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture,
                out value);
        }

        private static GUIStyle _rich;
        private static GUIStyle RichLabel()
        {
            if (_rich == null)
                _rich = new GUIStyle(GUI.skin.label) { richText = true };
            return _rich;
        }

        private static GUIStyle _header;
        /* заголовок-секция: жирный цветной текст */
        private static void Header(string text)
        {
            if (_header == null)
            {
                _header = new GUIStyle(GUI.skin.label) { richText = true, fontStyle = FontStyle.Bold, fontSize = 13 };
                _header.normal.textColor = new Color(0.55f, 0.8f, 1f);
            }
            GUILayout.Space(6);
            GUILayout.Label(text, _header);
        }

        /* серая подпись-подсказка мелким шрифтом */
        private static void Hint(string text)
        {
            GUILayout.Label($"<size=10><color=#aaaaaa>{text}</color></size>", RichLabel());
        }

        /* открыть/закрыть визуальный блок-рамку (group box) */
        private static void BeginBox() => GUILayout.BeginVertical(GUI.skin.box);
        private static void EndBox() => GUILayout.EndVertical();

        /* слайдер с подписью в одну строку */
        private static void Slider(string label, ref float value, float min, float max)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(120));
            value = GUILayout.HorizontalSlider(value, min, max);
            GUILayout.EndHorizontal();
        }
    }
}
