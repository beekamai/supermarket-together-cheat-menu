using BepInEx;
using BepInEx.Configuration;
using UnityEngine;

namespace BoxRecycler
{
    /// <summary>
    /// Чит-меню для Supermarket Together (BepInEx 5, Mono).
    /// F1 — меню, F8 — recycle пустых коробок, F9 — собрать упавшие товары.
    /// Подробности действий — в CheatActions / PlayerMods / CheatMenu.
    /// </summary>
    [BepInPlugin(Guid, Name, Version)]
    public class BoxRecyclerPlugin : BaseUnityPlugin
    {
        public const string Guid = "jaros.supermarket.cheatmenu";
        public const string Name = "Supermarket Cheat Menu";
        public const string Version = "2.0.0";

        private ConfigEntry<KeyCode> _menuKey;

        private PlayerMods _player;
        private Esp _esp;
        private CheatMenu _menu;
        private HotkeyManager _hotkeys;
        private SettingsStore _settings;
        private GravityWell _gravity;
        private PlayerListPanel _playerList;
        private ZoneOverlay _zones;
        private CustomZones _customZones;

        /* для восстановления состояния курсора при закрытии меню */
        private CursorLockMode _savedLock;
        private bool _savedVisible;
        private bool _cursorOverridden;
        private CustomCameraController _camCtrl;

        private void Awake()
        {
            _menuKey = Config.Bind("Hotkeys", "MenuKey", KeyCode.F1, "Открыть/закрыть чит-меню");

            CheatActions.Log = Logger;
            PlayerMods.Log = Logger;
            CheatActions.CoroutineRunner = (it) => StartCoroutine(it);

            _player = new PlayerMods();
            _esp = new Esp();
            _gravity = new GravityWell();
            _playerList = new PlayerListPanel();
            _customZones = new CustomZones();
            _zones = new ZoneOverlay(_gravity, _customZones);
            _hotkeys = new HotkeyManager(Config);
            _menu = new CheatMenu(_player, _esp, _hotkeys, _gravity, _playerList, _zones, _customZones);

            /* регистрируем назначаемые действия (дефолтные клавиши; меняются в конфиге/вкладке Бинды) */
            _hotkeys.Register("RecycleBoxes", "Переработать пустые коробки", KeyCode.F8, CheatActions.RecycleEmptyBoxes);
            _hotkeys.Register("CollectDropped", "Собрать упавшие товары", KeyCode.F9, CheatActions.CollectDroppedProducts);
            _hotkeys.Register("TeleportAim", "Телепорт к точке взгляда", KeyCode.F6, () => CheatActions.TeleportSelfToAim());
            _hotkeys.Register("DumpDiag", "Диагностика (дамп в лог)", KeyCode.F7, CheatActions.DumpBoxes);
            _hotkeys.Register("ToggleFly", "Полёт вкл/выкл", KeyCode.None, () => _player.FlyEnabled = !_player.FlyEnabled);
            _hotkeys.Register("ToggleNoclip", "Noclip вкл/выкл", KeyCode.None, () => _player.NoclipEnabled = !_player.NoclipEnabled);
            _hotkeys.Register("ToggleSpeed", "Speedhack вкл/выкл", KeyCode.None, () => _player.SpeedEnabled = !_player.SpeedEnabled);
            _hotkeys.Register("ToggleEsp", "ESP вкл/выкл", KeyCode.None, () => _esp.Enabled = !_esp.Enabled);
            _hotkeys.Register("ToggleAutoKnock", "Автокнок вкл/выкл", KeyCode.None, CheatActions.ToggleAutoKnock);
            _hotkeys.Register("TeleportBoxes", "Телепорт коробок к взгляду", KeyCode.None, CheatActions.TeleportBoxesToAim);
            _hotkeys.Register("DragNpc", "Гнать ближайшего NPC к взгляду", KeyCode.None, CheatActions.DragNearestNpcToAim);
            _hotkeys.Register("DragPlayer", "Гнать ближайшего игрока к взгляду", KeyCode.None, CheatActions.DragNearestPlayerToAim);
            _hotkeys.Register("DropLoot", "Выбить награбленное у воров", KeyCode.None, CheatActions.MakeThievesDropLoot);
            _hotkeys.Register("ClearTrash", "Убрать весь мусор", KeyCode.None, CheatActions.ClearAllTrash);
            _hotkeys.Register("ClearDebris", "Расчистить все завалы", KeyCode.None, CheatActions.ClearAllDebris);
            _hotkeys.Register("RefillShelves", "Заполнить полки товаром", KeyCode.None, CheatActions.RefillAssignedShelves);
            _hotkeys.Register("RefillNew", "Разложить новый товар из коробок", KeyCode.None, CheatActions.RefillNewProducts);
            _hotkeys.Register("AutoCheckout", "Автопробив касс", KeyCode.None, CheatActions.AutoCheckout);
            _hotkeys.Register("AddZone", "Добавить зону запрета (взгляд)", KeyCode.None, () => _customZones.AddZoneAtAim());
            _hotkeys.Register("DemolishWalls", "Снести все ломаемые стены", KeyCode.None, CheatActions.DemolishAllWalls);
            _hotkeys.Register("TogglePlayerList", "Панель игроков (Steam) вкл/выкл", KeyCode.None, () => _playerList.Visible = !_playerList.Visible);
            _hotkeys.Register("ToggleReconnect", "Авто-реконнект вкл/выкл", KeyCode.None, () => AutoReconnectPatch.Enabled = !AutoReconnectPatch.Enabled);
            _hotkeys.Register("RecycleAndCollect", "Коробки + собрать товары", KeyCode.None, () =>
            {
                CheatActions.RecycleEmptyBoxes();
                CheatActions.CollectDroppedProducts();
            });

            /* Harmony-патчи: бесконечная коробка + авто-реконнект */
            try
            {
                var harmony = new HarmonyLib.Harmony(Guid);
                harmony.PatchAll(typeof(InfiniteBoxPatch));
                harmony.PatchAll(typeof(AutoReconnectPatch));
                harmony.PatchAll(typeof(LeaveLobbyPatch));
                Logger.LogInfo("Harmony патчи применены (InfiniteBox, AutoReconnect, LeaveLobby)");
            }
            catch (System.Exception e) { Logger.LogError($"Harmony patch failed: {e}"); }

            /* загрузка сохранённых настроек (флаги тогглов применятся лениво модулями в Tick/Draw) */
            _settings = new SettingsStore(Config, _player, _esp, _menu);
            _settings.Apply();
            /* автокнок восстановлен в true — корутина не запущена, поднимаем её */
            if (CheatActions.AutoKnockEnabled)
            {
                CheatActions.AutoKnockEnabled = false;   /* ToggleAutoKnock сам инвертирует обратно в true и стартует */
                CheatActions.ToggleAutoKnock();
            }

            Logger.LogInfo($"{Name} v{Version} загружен. Меню: {_menuKey.Value}");
        }

        private void Update()
        {
            if (Input.GetKeyDown(_menuKey.Value))
            {
                _menu.Visible = !_menu.Visible;
                UpdateCursor();
            }

            _hotkeys.Tick();
            CheatActions.TickZoneProtection();   /* отброс игроков от зоны доставки */
            _customZones.Tick();                  /* отброс из пользовательских зон */

            /* гравиполе: колёсико меняет дистанцию в режиме прицеливания, ЛКМ ставит точку.
               !_menu.Visible — чтобы клик/колёсо в меню не ставили точку и не конфликтовали со ScrollView */
            if (_gravity.Aiming && !_menu.Visible)
            {
                float scroll = Input.GetAxis("Mouse ScrollWheel");
                if (Mathf.Abs(scroll) > 0.001f) _gravity.HandleScroll(scroll * 10f);
                if (Input.GetMouseButtonDown(0)) _gravity.PlacePoint();
            }
            _gravity.Tick();

            /* пока в игре и реконнект включён — запоминаем позицию для возврата после кика */
            if (AutoReconnectPatch.Enabled && AutoReconnectPatch.Status == AutoReconnectPatch.State.Idle
                && Mirror.NetworkClient.localPlayer != null)
                AutoReconnectPatch.RememberPosition();

            /* при открытом меню блокируем WASD-движение noclip/fly (печать в текстполях) */
            _player.SuppressMovementInput = _menu.Visible;
            _player.Tick();

            /* пока меню открыто — держим курсор разблокированным каждый кадр
               (игра сама перехватывает lock в своём Update) */
            if (_menu.Visible)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        private void UpdateCursor()
        {
            FreezeCamera(_menu.Visible);

            if (_menu.Visible)
            {
                if (!_cursorOverridden)
                {
                    _savedLock = Cursor.lockState;
                    _savedVisible = Cursor.visible;
                    _cursorOverridden = true;
                }
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else if (_cursorOverridden)
            {
                Cursor.lockState = _savedLock;
                Cursor.visible = _savedVisible;
                _cursorOverridden = false;
                _settings?.Save();   /* меню закрыли — сохраняем настройки на диск */
            }
        }

        /* заморозка поворота камеры/головы пока открыто меню.
           CustomCameraController.LateUpdate крутит и тело, и питч по мыши (Rewired) —
           .enabled=false замораживает оба, ходьба остаётся доступной */
        private void FreezeCamera(bool freeze)
        {
            if (_camCtrl == null && Camera.main != null)
                _camCtrl = Camera.main.GetComponent<CustomCameraController>();
            if (_camCtrl != null)
                _camCtrl.enabled = !freeze;
        }

        private void OnGUI()
        {
            _esp.Draw();
            _gravity.Draw();
            _zones.Draw();
            _playerList.Draw();
            _menu.Draw();
        }

        private void OnDestroy()
        {
            _settings?.Save();                                /* сохраняем ДО сброса флагов (ResetAll их обнулит) */
            _player?.ResetAll();
            CheatActions.AutoKnockEnabled = false;            /* остановить автокнок-корутину */
            if (_camCtrl != null) _camCtrl.enabled = true;   /* не оставить камеру замороженной */
        }
    }
}
