using BepInEx.Configuration;

namespace BoxRecycler
{
    /// <summary>
    /// Персист всех настроек чита в BepInEx config (секции General/Player/ESP/Inputs).
    /// Apply() — config → объекты (при старте). Capture()+Save() — объекты → config (при изменении).
    /// Тогглы опасных фич сохраняются, но применяются лениво самими модулями (Tick/Draw),
    /// когда игрок уже заспавнен — в Awake их трогать нельзя (GameData ещё null).
    /// </summary>
    internal class SettingsStore
    {
        private readonly ConfigFile _cfg;
        private readonly PlayerMods _player;
        private readonly Esp _esp;
        private readonly CheatMenu _menu;

        /* Player */
        private readonly ConfigEntry<bool> _speedOn;
        private readonly ConfigEntry<float> _speedMult;
        private readonly ConfigEntry<bool> _noclipOn;
        private readonly ConfigEntry<bool> _flyOn;
        private readonly ConfigEntry<float> _flySpeed;

        /* ESP */
        private readonly ConfigEntry<bool> _espOn;
        private readonly ConfigEntry<bool> _espThieves;
        private readonly ConfigEntry<bool> _espCustomers;
        private readonly ConfigEntry<bool> _espPlayers;
        private readonly ConfigEntry<bool> _espDropped;
        private readonly ConfigEntry<bool> _espBoxes;
        private readonly ConfigEntry<float> _espDist;

        /* General */
        private readonly ConfigEntry<bool> _infiniteBox;
        private readonly ConfigEntry<bool> _autoKnock;
        private readonly ConfigEntry<bool> _deliveryZone;
        private readonly ConfigEntry<float> _deliveryRadius;
        private readonly ConfigEntry<bool> _autoReconnect;

        /* Inputs (поля ввода меню) */
        private readonly ConfigEntry<string> _fundsAmount;
        private readonly ConfigEntry<string> _setFunds;
        private readonly ConfigEntry<string> _priceMult;
        private readonly ConfigEntry<string> _fpAmount;
        private readonly ConfigEntry<float> _empSpeed;
        private readonly ConfigEntry<float> _checkoutMult;
        private readonly ConfigEntry<string> _maxCustomers;

        internal SettingsStore(ConfigFile cfg, PlayerMods player, Esp esp, CheatMenu menu)
        {
            _cfg = cfg;
            _player = player;
            _esp = esp;
            _menu = menu;

            _speedOn = cfg.Bind("Player", "SpeedEnabled", false, "Speedhack включён");
            _speedMult = cfg.Bind("Player", "SpeedMultiplier", 2.5f, "Множитель скорости");
            _noclipOn = cfg.Bind("Player", "NoclipEnabled", false, "Noclip включён");
            _flyOn = cfg.Bind("Player", "FlyEnabled", false, "Полёт включён");
            _flySpeed = cfg.Bind("Player", "FlySpeed", 12f, "Скорость полёта");

            _espOn = cfg.Bind("ESP", "Enabled", false, "ESP включён");
            _espThieves = cfg.Bind("ESP", "ShowThieves", true, "ESP: воры");
            _espCustomers = cfg.Bind("ESP", "ShowCustomers", false, "ESP: покупатели");
            _espPlayers = cfg.Bind("ESP", "ShowPlayers", true, "ESP: игроки");
            _espDropped = cfg.Bind("ESP", "ShowDropped", true, "ESP: упавшие товары");
            _espBoxes = cfg.Bind("ESP", "ShowBoxes", false, "ESP: коробки");
            _espDist = cfg.Bind("ESP", "MaxDistance", 80f, "ESP: дистанция");

            _infiniteBox = cfg.Bind("General", "InfiniteBox", false, "Бесконечная коробка");
            _autoKnock = cfg.Bind("General", "AutoKnock", false, "Автокнок");
            _deliveryZone = cfg.Bind("General", "DeliveryZone", false, "Защита зоны доставки коробок");
            _deliveryRadius = cfg.Bind("General", "DeliveryZoneRadius", 4f, "Радиус зоны доставки");
            _autoReconnect = cfg.Bind("General", "AutoReconnect", false, "Авто-реконнект после кика");

            _fundsAmount = cfg.Bind("Inputs", "FundsAmount", "100000", "Поле: добавить денег");
            _setFunds = cfg.Bind("Inputs", "SetFunds", "1000000", "Поле: точный баланс");
            _priceMult = cfg.Bind("Inputs", "PriceMult", "5", "Поле: множитель цен");
            _fpAmount = cfg.Bind("Inputs", "FranchisePoints", "10", "Поле: очки франшизы");
            _empSpeed = cfg.Bind("Inputs", "EmployeeSpeed", 5f, "Поле: скорость сотрудников");
            _checkoutMult = cfg.Bind("Inputs", "CheckoutMult", 3f, "Поле: множитель кассы");
            _maxCustomers = cfg.Bind("Inputs", "MaxCustomers", "20", "Поле: макс. покупателей");
        }

        /* config → объекты (при старте). Тогглы пишем в флаги — модули применят их сами. */
        internal void Apply()
        {
            _player.SpeedEnabled = _speedOn.Value;
            _player.SpeedMultiplier = _speedMult.Value;
            _player.NoclipEnabled = _noclipOn.Value;
            _player.FlyEnabled = _flyOn.Value;
            _player.FlySpeed = _flySpeed.Value;

            _esp.Enabled = _espOn.Value;
            _esp.ShowThieves = _espThieves.Value;
            _esp.ShowCustomers = _espCustomers.Value;
            _esp.ShowPlayers = _espPlayers.Value;
            _esp.ShowDropped = _espDropped.Value;
            _esp.ShowBoxes = _espBoxes.Value;
            _esp.MaxDistance = _espDist.Value;

            InfiniteBoxPatch.Enabled = _infiniteBox.Value;
            CheatActions.AutoKnockEnabled = _autoKnock.Value;
            CheatActions.DeliveryZoneEnabled = _deliveryZone.Value;
            CheatActions.DeliveryZoneRadius = _deliveryRadius.Value;
            AutoReconnectPatch.Enabled = _autoReconnect.Value;

            _menu.FundsAmount = _fundsAmount.Value;
            _menu.SetFundsField = _setFunds.Value;
            _menu.PriceMult = _priceMult.Value;
            _menu.FpAmount = _fpAmount.Value;
            _menu.EmpSpeed = _empSpeed.Value;
            _menu.CheckoutMult = _checkoutMult.Value;
            _menu.MaxCustomers = _maxCustomers.Value;
        }

        /* объекты → config + запись на диск */
        internal void Save()
        {
            _speedOn.Value = _player.SpeedEnabled;
            _speedMult.Value = _player.SpeedMultiplier;
            _noclipOn.Value = _player.NoclipEnabled;
            _flyOn.Value = _player.FlyEnabled;
            _flySpeed.Value = _player.FlySpeed;

            _espOn.Value = _esp.Enabled;
            _espThieves.Value = _esp.ShowThieves;
            _espCustomers.Value = _esp.ShowCustomers;
            _espPlayers.Value = _esp.ShowPlayers;
            _espDropped.Value = _esp.ShowDropped;
            _espBoxes.Value = _esp.ShowBoxes;
            _espDist.Value = _esp.MaxDistance;

            _infiniteBox.Value = InfiniteBoxPatch.Enabled;
            _autoKnock.Value = CheatActions.AutoKnockEnabled;
            _deliveryZone.Value = CheatActions.DeliveryZoneEnabled;
            _deliveryRadius.Value = CheatActions.DeliveryZoneRadius;
            _autoReconnect.Value = AutoReconnectPatch.Enabled;

            _fundsAmount.Value = _menu.FundsAmount;
            _setFunds.Value = _menu.SetFundsField;
            _priceMult.Value = _menu.PriceMult;
            _fpAmount.Value = _menu.FpAmount;
            _empSpeed.Value = _menu.EmpSpeed;
            _checkoutMult.Value = _menu.CheckoutMult;
            _maxCustomers.Value = _menu.MaxCustomers;

            _cfg.Save();
        }
    }
}
