using System.Collections;
using HarmonyLib;
using StarterAssets;
using Steamworks;
using UnityEngine;

namespace BoxRecycler
{
    /// <summary>
    /// Авто-реконнект после кика хостом. Кик = connectionToClient.Disconnect() закрывает только
    /// Mirror/P2P, из Steam-лобби НЕ выкидывает — SteamLobby.Instance.CurrentLobbyID остаётся валидным.
    /// Harmony-prefix на CustomNetworkManager.OnClientDisconnect: при включённом тоггле глушим
    /// оригинал (чтобы игровой FSM не утащил в главное меню) и повторно заходим в то же лобби.
    /// </summary>
    [HarmonyPatch(typeof(CustomNetworkManager), "OnClientDisconnect")]
    internal static class AutoReconnectPatch
    {
        internal static bool Enabled;
        internal static bool RestorePosition = true;   /* вернуть на место до кика, а не на спавн */
        internal static bool IntentionalLeave;   /* ставится при штатном выходе (LeaveLobby) */

        /* статус для индикации */
        internal enum State { Idle, Reconnecting, Restoring, Failed }
        internal static State Status = State.Idle;

        /* последняя позиция игрока до дисконнекта (обновляется из Plugin.Update пока в игре) */
        internal static Vector3 LastPosition;
        internal static float LastYaw;
        private static bool _hasLastPos;

        internal static void RememberPosition()
        {
            var fpc = FirstPersonController.Instance;
            if (fpc == null) return;
            LastPosition = fpc.transform.position;
            LastYaw = fpc.transform.eulerAngles.y;
            _hasLastPos = true;
        }

        [HarmonyPrefix]
        private static bool Prefix(CustomNetworkManager __instance)
        {
            if (!Enabled) return true;                    /* выключено — обычное поведение */
            if (IntentionalLeave) { IntentionalLeave = false; return true; }  /* сам вышел — не реконнект */
            if (Mirror.NetworkServer.active) return true; /* мы хост — не реконнектимся */
            if (SteamLobby.Instance == null) return true;
            /* нечем/некому реконнектиться — НЕ глушим оригинал, иначе игрок зависнет без меню/попапа */
            if (SteamLobby.Instance.CurrentLobbyID == 0) { CheatActions.Log?.LogWarning("[reconnect] нет CurrentLobbyID"); return true; }
            if (CheatActions.CoroutineRunner == null) return true;

            CheatActions.Log?.LogInfo("Авто-реконнект: дисконнект перехвачен, переподключаюсь…");
            CheatActions.CoroutineRunner.Invoke(Reconnect(__instance));
            return false;                                 /* глушим оригинал — FSM не уведёт в меню */
        }

        private static IEnumerator Reconnect(CustomNetworkManager mgr)
        {
            Status = State.Reconnecting;

            /* дать Mirror закрыть старое соединение (NetworkClient.Shutdown в caller'е сбросит флаги) */
            float waited = 0f;
            while ((Mirror.NetworkClient.active || Mirror.NetworkClient.isConnected) && waited < 5f)
            {
                waited += Time.deltaTime;
                yield return null;
            }
            yield return new WaitForSeconds(0.5f);

            /* быстрый путь: networkAddress (SteamID хоста) сохранён с первого коннекта,
               StartClient минует Steam lobby round-trip и FSM-событие Send_Data_2 */
            bool fastOk = false;
            if (mgr != null && !Mirror.NetworkClient.active && !Mirror.NetworkClient.activeHost)
            {
                CheatActions.Log?.LogInfo("Авто-реконнект: быстрый StartClient");
                try { mgr.StartClient(); fastOk = true; }
                catch (System.Exception e) { CheatActions.Log?.LogWarning($"StartClient упал: {e.Message}"); }
            }

            /* ждём установления соединения; если быстрый путь не поднялся за 4с — fallback на JoinLobby */
            if (fastOk)
            {
                float t = 0f;
                while (!Mirror.NetworkClient.isConnected && t < 4f) { t += Time.deltaTime; yield return null; }
            }

            if (!Mirror.NetworkClient.isConnected)
            {
                var lobby = SteamLobby.Instance;
                if (lobby != null && lobby.CurrentLobbyID != 0)
                {
                    CheatActions.Log?.LogInfo($"Авто-реконнект: fallback JoinLobby {lobby.CurrentLobbyID}");
                    try { lobby.JoinLobby((CSteamID)lobby.CurrentLobbyID); }
                    catch (System.Exception e) { CheatActions.Log?.LogWarning($"JoinLobby упал: {e.Message}"); }
                }
            }

            /* дождаться спавна локального игрока, затем вернуть управление */
            Status = State.Restoring;
            float spawnWait = 0f;
            while (Mirror.NetworkClient.localPlayer == null && spawnWait < 15f)
            {
                spawnWait += Time.deltaTime;
                yield return null;
            }

            if (Mirror.NetworkClient.localPlayer != null)
            {
                yield return new WaitForSeconds(0.3f);   /* дать FirstPersonController.Start отработать */
                RestoreControl();
                Status = State.Idle;
                CheatActions.Log?.LogInfo("Авто-реконнект: управление восстановлено");
            }
            else
            {
                Status = State.Failed;
                CheatActions.Log?.LogWarning("Авто-реконнект: игрок не заспавнился (лобби закрыто?)");
            }
        }

        /* снять застрявшие блокировки ввода после реконнекта.
           allowPlayerInput пересчитывается из источников каждый кадр — гасим источники, а не его. */
        private static void RestoreControl()
        {
            /* глобальные FSM-флаги переживают реконнект (модалка HostDisconnect ставит InOptions) */
            try
            {
                var g = HutongGames.PlayMaker.FsmVariables.GlobalVariables;
                if (g != null)
                {
                    var chat = g.GetFsmBool("InChat"); if (chat != null) chat.Value = false;
                    var opts = g.GetFsmBool("InOptions"); if (opts != null) opts.Value = false;
                }
            }
            catch (System.Exception e) { CheatActions.Log?.LogWarning($"FSM reset: {e.Message}"); }

            /* instance-поля нового FirstPersonController (страховка) */
            var fpc = StarterAssets.FirstPersonController.Instance;
            if (fpc != null)
            {
                fpc.inEvent = false;
                fpc.inCameraEvent = false;
                fpc.inVehicle = false;
                fpc.isBeingPushed = false;
                fpc.isTeleporting = false;
            }
            /* камера переживает реконнект — сбросим её блокировки */
            if (Camera.main != null)
            {
                var cc = Camera.main.GetComponent<CustomCameraController>();
                if (cc != null) { cc.inVehicle = false; }
            }

            /* вернуть игрока на место, где он был до кика (а не на точку спавна) */
            if (RestorePosition && _hasLastPos && fpc != null)
            {
                var fpt = fpc.GetComponent<FirstPersonTransform>();
                if (fpt != null)
                {
                    fpt.coroutineActivator(LastPosition, LastYaw);
                    CheatActions.Log?.LogInfo($"Авто-реконнект: возврат на {LastPosition}");
                }
            }
        }
    }

    /// <summary>Штатный выход из лобби — помечаем, чтобы авто-реконнект не тянул обратно.</summary>
    [HarmonyPatch(typeof(SteamLobby), "LeaveLobby")]
    internal static class LeaveLobbyPatch
    {
        [HarmonyPrefix]
        private static void Prefix() => AutoReconnectPatch.IntentionalLeave = true;
    }
}
