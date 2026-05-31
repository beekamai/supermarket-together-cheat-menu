using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using StarterAssets;
using UnityEngine;

namespace BoxRecycler
{
    /// <summary>
    /// Один назначаемый хоткей: действие + клавиша (персистится в BepInEx config).
    /// </summary>
    internal class Hotkey
    {
        internal readonly string Id;
        internal readonly string Label;
        internal readonly Action Action;
        internal readonly ConfigEntry<KeyCode> Entry;

        internal KeyCode Key
        {
            get => Entry.Value;
            set => Entry.Value = value;
        }

        internal Hotkey(string id, string label, Action action, ConfigEntry<KeyCode> entry)
        {
            Id = id;
            Label = label;
            Action = action;
            Entry = entry;
        }
    }

    /// <summary>
    /// Реестр хоткеев: регистрация действий, опрос клавиш каждый кадр, перехват назначения (rebind).
    /// Биндинги хранятся в секции [Hotkeys] конфига и переживают перезапуск.
    /// </summary>
    internal class HotkeyManager
    {
        private readonly ConfigFile _config;
        private readonly List<Hotkey> _hotkeys = new List<Hotkey>();

        internal IReadOnlyList<Hotkey> Hotkeys => _hotkeys;

        /* действие, ожидающее назначения новой клавиши (rebind-режим) */
        internal Hotkey Rebinding;

        internal HotkeyManager(ConfigFile config)
        {
            _config = config;
        }

        /// <summary>Зарегистрировать действие с дефолтной клавишей. Клавиша берётся из конфига если задана.</summary>
        internal void Register(string id, string label, KeyCode defaultKey, Action action)
        {
            var entry = _config.Bind("Hotkeys", id, defaultKey, label);
            _hotkeys.Add(new Hotkey(id, label, action, entry));
        }

        /// <summary>Опрос клавиш + обработка rebind. Вызывать каждый кадр из Update.</summary>
        internal void Tick()
        {
            /* режим назначения: ловим следующую нажатую клавишу */
            if (Rebinding != null)
            {
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    Rebinding = null;               /* отмена */
                    return;
                }
                foreach (KeyCode kc in System.Enum.GetValues(typeof(KeyCode)))
                {
                    if (kc == KeyCode.Escape || kc == KeyCode.Mouse0 || kc == KeyCode.Mouse1) continue;
                    if (Input.GetKeyDown(kc))
                    {
                        Rebinding.Key = kc;
                        Rebinding = null;
                        return;
                    }
                }
                return;                              /* пока назначаем — обычные хоткеи не срабатывают */
            }

            foreach (var hk in _hotkeys)
            {
                if (hk.Key == KeyCode.None) continue;
                if (Input.GetKeyDown(hk.Key))
                {
                    if (InputBlocked()) continue;   /* открыт чат/меню опций — не применяем бинды */
                    try { hk.Action(); }
                    catch (Exception e) { CheatActions.Log?.LogError($"[hotkey {hk.Id}] {e}"); }
                }
            }
        }

        /* игрок печатает в чат (T)/в меню опций/в событии — глушим бинды.
           Опираемся на allowPlayerInput самого контроллера: игра ставит его false
           при inChat/inOptions/inEvent/... — это покрывает ВСЕ случаи блокировки ввода. */
        private static bool InputBlocked()
        {
            try
            {
                var fpc = StarterAssets.FirstPersonController.Instance;
                if (fpc != null && !fpc.allowPlayerInput) return true;
            }
            catch { }
            /* запасной путь — глобальные FSM-флаги (если контроллера нет) */
            try
            {
                var g = HutongGames.PlayMaker.FsmVariables.GlobalVariables;
                if (g == null) return false;
                var chat = g.GetFsmBool("InChat");
                var opts = g.GetFsmBool("InOptions");
                return (chat != null && chat.Value) || (opts != null && opts.Value);
            }
            catch { return false; }
        }

        internal void StartRebind(Hotkey hk) => Rebinding = hk;

        internal void ClearKey(Hotkey hk) => hk.Key = KeyCode.None;
    }
}
