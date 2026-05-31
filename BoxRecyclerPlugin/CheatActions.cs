using System;
using System.Collections.Generic;
using BepInEx.Logging;
using Mirror;
using StarterAssets;
using UnityEngine;

namespace BoxRecycler
{
    /// <summary>
    /// Все сетевые чит-действия. Опираются на Cmd с requiresAuthority = false
    /// (работают с любого клиента) либо на прямые серверные поля (помечены HOST-ONLY).
    /// </summary>
    internal static class CheatActions
    {
        internal static ManualLogSource Log;

        /* Plugin (MonoBehaviour) регистрирует сюда запуск корутин — статика сама не может */
        internal static System.Action<System.Collections.IEnumerator> CoroutineRunner;

        /* выдать N очков франшизы: host напрямую, гость — корутиной порциями */
        internal static void GiveFranchisePointsSmart(int amount)
        {
            if (!Ready(out var gd)) return;
            if (IsHost)
            {
                gd.NetworkgameFranchisePoints = gd.gameFranchisePoints + amount;
                Log?.LogInfo($"+{amount} очков франшизы (host)");
            }
            else if (CoroutineRunner != null)
            {
                CoroutineRunner(GiveFranchisePointsRoutine(amount));
            }
        }

        /* ---------- helpers ---------- */

        private static GameData GD => GameData.Instance;

        private static bool Ready(out GameData gd)
        {
            gd = GameData.Instance;
            if (gd == null)
            {
                Log?.LogWarning("GameData.Instance == null — не в игре?");
                return false;
            }
            if (!NetworkClient.active || !NetworkClient.ready)
            {
                Log?.LogWarning("Сетевой клиент не готов");
                return false;
            }
            return true;
        }

        internal static bool IsHost => NetworkServer.active;

        internal static float CurrentFunds => GameData.Instance != null ? GameData.Instance.gameFunds : 0f;

        /* ---------- деньги ---------- */

        internal static void AddFunds(float amount)
        {
            if (!Ready(out var gd)) return;
            gd.CmdAlterFunds(amount);
            Log?.LogInfo($"+${amount:0.##}");
        }

        internal static void SetFunds(float target)
        {
            if (!Ready(out var gd)) return;
            float delta = target - gd.gameFunds;
            gd.CmdAlterFunds(delta);
            Log?.LogInfo($"Баланс → ${target:0.##} (дельта {delta:0.##})");
        }

        /* ---------- франшизы / тиры товаров ---------- */

        internal static void UnlockAllFranchises()
        {
            if (!Ready(out var gd)) return;
            var pl = ProductListing.Instance;
            if (pl == null || pl.unlockedProductTiers == null) { Log?.LogWarning("ProductListing недоступен"); return; }

            int n = 0;
            for (int i = 0; i < pl.unlockedProductTiers.Length; i++)
            {
                if (!pl.unlockedProductTiers[i])
                {
                    gd.CmdAcquireFranchise(i);
                    n++;
                }
            }
            Log?.LogInfo($"Разблокировано тиров: {n}");
        }

        /* ---------- перки ---------- */

        internal static void UnlockAllPerks()
        {
            if (!Ready(out var gd)) return;
            var um = gd.GetComponent<UpgradesManager>();
            if (um == null || um.extraUpgrades == null) { Log?.LogWarning("UpgradesManager недоступен"); return; }

            int n = 0;
            for (int i = 0; i < um.extraUpgrades.Length; i++)
            {
                if (!um.extraUpgrades[i])
                {
                    try { um.CmdAcquirePerk(i, 0); n++; }
                    catch (Exception e) { Log?.LogWarning($"perk {i}: {e.Message}"); }
                }
            }
            Log?.LogInfo($"Куплено перков: {n}");
        }

        /* ---------- цены ---------- */

        internal static void MultiplyPrices(float mult)
        {
            if (!Ready(out var gd)) return;
            var pl = ProductListing.Instance;
            if (pl == null || pl.productPlayerPricing == null || pl.productsData == null || pl.tierInflation == null)
            {
                Log?.LogWarning("ProductListing недоступен");
                return;
            }

            int n = 0;
            foreach (int id in pl.availableProducts)
            {
                if (id < 0 || id >= pl.productPlayerPricing.Length || id >= pl.productsData.Length) continue;
                var pd = pl.productsData[id];
                if (pd == null) continue;
                int tier = pd.productTier;
                if (tier < 0 || tier >= pl.tierInflation.Length) continue;

                /* рыночная (оригинальная) цена = basePricePerUnit * tierInflation[tier],
                   как в PricingMachine — множим её, а не текущую productPlayerPricing */
                float market = pd.basePricePerUnit * pl.tierInflation[tier];
                if (market <= 0f) continue;
                pl.CmdUpdateProductPrice(id, market * mult);
                n++;
            }
            Log?.LogInfo($"Цены ×{mult:0.##} от рыночной применены к {n} товарам");
        }

        /* ---------- коробки: переработать все пустые ---------- */

        /* публичный доступ к наземным коробкам (для GravityWell) */
        internal static System.Collections.Generic.List<BoxData> GroundBoxes() => GetGroundBoxes(onlyEmpty: false, groundOnly: true);

        /* признак "наземная коробка в зале" — родитель Boxes/boxesOBJ (не склад/мануфактура/руки) */
        private static bool IsGroundBox(BoxData box)
        {
            var p = box.transform.parent;
            if (p == null) return true;                 /* в корне сцены — наземная */
            string pn = p.name;
            return pn == "Boxes" || pn.StartsWith("Boxes") || pn == "boxesOBJ";
        }

        /* Сетевые коробки через FindObjectsOfType (у гостя boxesOBJ локально пуст,
           коробки разбросаны по разным родителям: '<root>', 'ManufacturingBoxes' и т.п.).
           Фильтр: есть NetworkIdentity (можно деспавнить/двигать по сети) и НЕ в руках игрока.
           groundOnly=true → только коробки в зале (для recycle/обычного ТП). */
        private static List<BoxData> GetGroundBoxes(bool onlyEmpty, bool groundOnly = false)
        {
            var list = new List<BoxData>();
            foreach (var box in UnityEngine.Object.FindObjectsOfType<BoxData>())
            {
                if (box == null) continue;
                if (onlyEmpty && box.numberOfProducts != 0) continue;
                if (box.GetComponent<Mirror.NetworkIdentity>() == null) continue;       /* не сетевая (превью в руках) */
                if (box.GetComponentInParent<FirstPersonController>() != null) continue; /* в руках игрока */
                if (groundOnly && !IsGroundBox(box)) continue;
                list.Add(box);
            }
            return list;
        }

        internal static void RecycleEmptyBoxes()
        {
            if (!Ready(out var gd)) return;

            var spawner = gd.GetComponent<NetworkSpawner>();
            if (spawner == null) { Log?.LogWarning("NetworkSpawner недоступен"); return; }

            var um = gd.GetComponent<UpgradesManager>();
            int factor = um != null ? um.boxRecycleFactor : 1;
            float rewardPerBox = 1.5f * factor;

            var empties = GetGroundBoxes(onlyEmpty: true, groundOnly: true);   /* recycle — только зал, не склад */
            if (empties.Count == 0) { Log?.LogInfo("Пустых наземных коробок нет"); return; }

            foreach (var box in empties)
                spawner.CmdDestroyBox(box.gameObject);

            float total = rewardPerBox * empties.Count;
            gd.CmdAlterFunds(total);
            if (StatisticsManager.Instance != null)
                StatisticsManager.Instance.totalBoxesRecycled += empties.Count;

            Log?.LogInfo($"Переработано {empties.Count} коробок, +${total:0.##}");
        }

        /* ---------- ДИАГНОСТИКА: расположение коробок в сцене ---------- */

        internal static void DumpBoxes()
        {
            var all = UnityEngine.Object.FindObjectsOfType<BoxData>();
            Log?.LogInfo($"=== DUMP BoxData: всего в сцене {all.Length} ===");

            var npc = NPC_Manager.Instance;
            string boxesObjName = npc != null && npc.boxesOBJ != null ? npc.boxesOBJ.name : "<null>";
            int boxesObjChildren = npc != null && npc.boxesOBJ != null ? npc.boxesOBJ.transform.childCount : -1;
            Log?.LogInfo($"boxesOBJ='{boxesObjName}', прямых детей={boxesObjChildren}");

            int empty = 0, full = 0;
            for (int i = 0; i < all.Length; i++)
            {
                var b = all[i];
                if (b.numberOfProducts == 0) empty++; else full++;
                if (i < 25)
                {
                    var t = b.transform;
                    string parentName = t.parent != null ? t.parent.name : "<root>";
                    string grandParent = t.parent != null && t.parent.parent != null ? t.parent.parent.name : "-";
                    Log?.LogInfo($"  [{i}] '{t.name}' num={b.numberOfProducts} prod={b.productID} active={b.gameObject.activeInHierarchy} parent='{parentName}' gp='{grandParent}'");
                }
            }
            Log?.LogInfo($"=== Итого: пустых(num==0)={empty}, непустых={full} ===");

            /* --- диагностика игроков/сети для телепорта чужих --- */
            Log?.LogInfo($"=== NET: isServer(host)={NetworkServer.active}, isClient={NetworkClient.active} ===");
            var cnm = Mirror.NetworkManager.singleton as CustomNetworkManager;
            if (cnm != null)
            {
                Log?.LogInfo($"GamePlayers: {cnm.GamePlayers.Count}");
                foreach (var poc in cnm.GamePlayers)
                {
                    if (poc == null) continue;
                    var go = poc.gameObject;
                    /* перечислим компоненты игрока — ищем SmoothSyncMirror для телепорта чужих */
                    var comps = go.GetComponents<Component>();
                    var names = new System.Text.StringBuilder();
                    foreach (var c in comps) { if (c != null) { names.Append(c.GetType().Name); names.Append(' '); } }
                    bool hasSmooth = go.GetComponentInChildren<Smooth.SmoothSyncMirror>(true) != null;
                    Log?.LogInfo($"  Player '{poc.PlayerName}' connID={poc.ConnectionID} pos={go.transform.position} SmoothSync={hasSmooth}");
                    Log?.LogInfo($"    comps: {names}");
                }
            }
            else Log?.LogInfo("CustomNetworkManager.singleton == null");
        }


        internal static void MakeThievesDropLoot()
        {
            if (!Ready(out _)) return;
            var npc = NPC_Manager.Instance;
            if (npc == null || npc.customersnpcParentOBJ == null) { Log?.LogWarning("customersnpcParentOBJ недоступен"); return; }

            int n = 0;
            var parent = npc.customersnpcParentOBJ.transform;
            for (int i = 0; i < parent.childCount; i++)
            {
                var info = parent.GetChild(i).GetComponent<NPC_Info>();
                if (info == null || !IsThief(info)) continue;   /* только воры — не дёргаем обычных покупателей */
                info.CmdAnimationPlay(0);
                n++;
            }
            Log?.LogInfo($"Выбито награбленное у {n} воров");
        }

        /* ---------- собрать все упавшие товары (деньги в кассу) ---------- */

        internal static void CollectDroppedProducts()
        {
            if (!Ready(out _)) return;
            var drops = UnityEngine.Object.FindObjectsOfType<StolenProductSpawn>();
            if (drops == null || drops.Length == 0) { Log?.LogInfo("Упавших товаров нет"); return; }

            foreach (var d in drops)
                d.CmdRecoverStolenProduct();
            Log?.LogInfo($"Собрано упавших товаров: {drops.Length}");
        }

        /* ---------- толкнуть всех (NPC + игроков) ---------- */

        internal static void PushEveryone(float force)
        {
            if (!Ready(out _)) return;
            int npcN = 0, plN = 0;

            var npc = NPC_Manager.Instance;
            if (npc != null && npc.customersnpcParentOBJ != null)
            {
                var parent = npc.customersnpcParentOBJ.transform;
                for (int i = 0; i < parent.childCount; i++)
                {
                    var info = parent.GetChild(i).GetComponent<NPC_Info>();
                    if (info == null) continue;
                    info.CmdPushAgentViaTransform(RandomPush(force));
                    npcN++;
                }
            }

            var self = FirstPersonController.Instance != null ? FirstPersonController.Instance.gameObject : null;
            foreach (var pn in UnityEngine.Object.FindObjectsOfType<PlayerNetwork>())
            {
                /* isLocalPlayer надёжнее сравнения GameObject: PlayerNetwork и
                   FirstPersonController могут висеть на разных объектах иерархии */
                if (pn.isLocalPlayer) continue;
                if (self != null && pn.gameObject == self) continue;
                pn.PushPlayerFromDebtCollector(RandomPush(force));
                plN++;
            }
            Log?.LogInfo($"Толкнули {npcN} NPC и {plN} игроков");
        }

        private static Vector3 RandomPush(float force)
        {
            /* немного вверх + случайное горизонтальное направление */
            var ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            return new Vector3(Mathf.Cos(ang), 0.4f, Mathf.Sin(ang)).normalized * force;
        }

        /* ---------- автокнок: непрерывный толчок всех игроков ---------- */

        internal static bool AutoKnockEnabled;
        private static bool _autoKnockRunning;

        internal static void ToggleAutoKnock()
        {
            AutoKnockEnabled = !AutoKnockEnabled;
            Log?.LogInfo($"Автокнок: {(AutoKnockEnabled ? "ВКЛ" : "выкл")}");
            if (AutoKnockEnabled && !_autoKnockRunning && CoroutineRunner != null)
                CoroutineRunner(AutoKnockRoutine());
        }

        /* пока включён — толкаем всех чужих игроков тактами (гейт isBeingPushed ~1.5с,
           поэтому такт 1.6с — чаще бессмысленно, Rpc отбросится).
           _autoKnockRunning защищает от двойного запуска при быстром выкл→вкл */
        private static System.Collections.IEnumerator AutoKnockRoutine()
        {
            _autoKnockRunning = true;
            try
            {
                while (AutoKnockEnabled)
                {
                    if (NetworkClient.active)
                    {
                        var self = FirstPersonController.Instance != null ? FirstPersonController.Instance.gameObject : null;
                        foreach (var pn in UnityEngine.Object.FindObjectsOfType<PlayerNetwork>())
                        {
                            if (pn == null || pn.isLocalPlayer) continue;
                            if (self != null && pn.gameObject == self) continue;
                            pn.PushPlayerFromDebtCollector(RandomPush(14f));
                        }
                    }
                    yield return new WaitForSeconds(1.6f);
                }
            }
            finally { _autoKnockRunning = false; }
        }

        /* ---------- очки франшизы ---------- */

        /* минимальный i, при котором T(i)=50*i*(i+1) > exp — текущий уровень франшизы */
        private static int FranchiseLevel(int exp)
        {
            int sum = 0;
            for (int i = 1; i < 100000; i++)
            {
                sum += i * 100;
                if (sum > exp) return i;
            }
            return 1;
        }

        /// <summary>
        /// Гость: набор N очков франшизы порциями. Сервер даёт +1 очко за вызов CmdAlterFunds
        /// (break + ратчет lastAwardedFranchiseLevel), поэтому льём ровно на 1 уровень за раз
        /// и ждём прилёта syncvar опыта перед следующей порцией. Запускается из Plugin (MonoBehaviour).
        /// </summary>
        internal static System.Collections.IEnumerator GiveFranchisePointsRoutine(int count)
        {
            if (GameData.Instance == null || !NetworkClient.active) yield break;
            var gd = GameData.Instance;

            float spent = 0f;   /* сколько влили — вернём в конце, чтобы баланс не изменился */
            for (int k = 0; k < count; k++)
            {
                if (gd == null || !NetworkClient.active) yield break;   /* игрок вышел/сменил сцену */
                int exp = gd.gameFranchiseExperience;
                int level = FranchiseLevel(exp);
                int nextThreshold = 50 * level * (level + 1);     /* T(level): выход в level+1 */
                float value2 = Mathf.Clamp(0.5f - level * 0.004f, 0.05f, 1f);
                int expNeeded = (nextThreshold - exp) + 1;        /* только перешагнуть один порог */
                if (expNeeded < 1) expNeeded = 1;
                float funds = Mathf.Ceil(expNeeded / value2) + 1f;

                gd.CmdAlterFunds(funds);
                spent += funds;

                /* ждём прилёта обновлённого опыта (RTT), максимум ~2с на порцию */
                int before = exp;
                float waited = 0f;
                while (gd.gameFranchiseExperience <= before && waited < 2f)
                {
                    waited += Time.deltaTime;
                    yield return null;
                }
            }

            /* возврат потраченного: CmdAlterFunds(<0) не даёт опыта (он только при >0),
               поэтому набранные очки/уровень остаются, а баланс откатывается к исходному */
            if (gd != null && spent > 0f)
                gd.CmdAlterFunds(-spent);

            Log?.LogInfo($"Гость: {count} очков франшизы набрано, возвращено ${spent:0.##}");
        }

        /* ---------- авторасширение территории ---------- */

        internal static void ExpandEverything()
        {
            if (!Ready(out var gd)) return;
            var um = gd.GetComponent<UpgradesManager>();
            if (um == null) { Log?.LogWarning("UpgradesManager недоступен"); return; }

            int space = 0, storage = 0, addon = 0;

            if (um.storeSpaceUpgrades != null)
                for (int i = 0; i < um.storeSpaceUpgrades.Length; i++)
                    if (!um.storeSpaceUpgrades[i]) { um.CmdAddSpace(i); space++; }

            if (um.storageSpaceUpgrades != null)
                for (int i = 0; i < um.storageSpaceUpgrades.Length; i++)
                    if (!um.storageSpaceUpgrades[i]) { um.CmdAddStorage(i); storage++; }

            if (um.addonsBought != null)
                for (int i = 0; i < um.addonsBought.Length; i++)
                    if (!um.addonsBought[i]) { um.CmdAddAddon(i); addon++; }

            Log?.LogInfo($"Авторасширение: space +{space}, storage +{storage}, addon +{addon} (сервер отвергнет невалидные)");
        }

        /* ---------- телепорт СЕБЯ в точку взгляда ---------- */

        internal static void TeleportSelfToAim(float maxDist = 200f)
        {
            if (FirstPersonController.Instance == null) { Log?.LogWarning("игрок недоступен"); return; }
            var cam = Camera.main;
            if (cam == null) { Log?.LogWarning("камера недоступна"); return; }

            Vector3 target;
            if (Physics.Raycast(cam.transform.position + cam.transform.forward * 0.5f, cam.transform.forward, out var hit, maxDist, ~0, QueryTriggerInteraction.Ignore))
                target = hit.point + Vector3.up * 1f;          /* чуть над поверхностью */
            else
                target = cam.transform.position + cam.transform.forward * 10f;

            var fpt = FirstPersonController.Instance.GetComponent<FirstPersonTransform>();
            if (fpt == null) { Log?.LogWarning("FirstPersonTransform нет"); return; }
            float yRot = FirstPersonController.Instance.transform.eulerAngles.y;
            fpt.coroutineActivator(target, yRot);
            Log?.LogInfo($"Телепорт себя → {target}");
        }

        /* ---------- список игроков (для ESP/админки) ---------- */

        internal static System.Collections.Generic.List<PlayerObjectController> GetPlayers()
        {
            var cnm = Mirror.NetworkManager.singleton as CustomNetworkManager;
            return cnm != null ? cnm.GamePlayers : new System.Collections.Generic.List<PlayerObjectController>();
        }

        /* ---------- админка: кик / тюрьма (только host) ---------- */

        internal static void KickPlayer(PlayerObjectController poc)
        {
            if (!IsHost) { Log?.LogWarning("Кик — только host"); return; }
            if (poc == null) return;
            if (poc.ConnectionID == 0) { Log?.LogWarning("Нельзя кикнуть хоста"); return; }
            var pp = poc.GetComponent<PlayerPermissions>();
            if (pp != null) { pp.KPlayer(); Log?.LogInfo($"Кик: {poc.PlayerName}"); }
        }

        internal static void JailPlayer(PlayerObjectController poc, int times = 30)
        {
            if (!IsHost) { Log?.LogWarning("Тюрьма — только host"); return; }
            if (poc == null) return;
            var pp = poc.GetComponent<PlayerPermissions>();
            if (pp != null) { pp.JPlayer(times); Log?.LogInfo($"Тюрьма ({times}s): {poc.PlayerName}"); }
        }

        /* ---------- телепорт чужого игрока (host, если возможно) ---------- */

        internal static void TeleportPlayerToAim(PlayerObjectController poc, float maxDist = 200f)
        {
            if (!IsHost) { Log?.LogWarning("Телепорт чужих — только host"); return; }
            if (poc == null) return;
            var cam = Camera.main;
            if (cam == null) return;

            Vector3 target;
            if (Physics.Raycast(cam.transform.position + cam.transform.forward * 0.5f, cam.transform.forward, out var hit, maxDist, ~0, QueryTriggerInteraction.Ignore))
                target = hit.point + Vector3.up * 1f;
            else
                target = cam.transform.position + cam.transform.forward * 10f;

            /* пробуем SmoothSyncMirror (серверный телепорт любого объекта) */
            var smooth = poc.GetComponentInChildren<Smooth.SmoothSyncMirror>(true);
            if (smooth != null)
            {
                smooth.teleportAnyObjectFromServer(target, poc.transform.rotation, poc.transform.localScale);
                Log?.LogInfo($"Телепорт {poc.PlayerName} → {target} (SmoothSync)");
            }
            else
            {
                Log?.LogWarning($"У {poc.PlayerName} нет SmoothSyncMirror — произвольный телепорт чужих недоступен");
            }
        }

        /* точка, куда смотрит игрок (рейкаст из камеры) */
        internal static bool TryGetAimPoint(out Vector3 point, float maxDist = 200f)
        {
            point = Vector3.zero;
            var cam = Camera.main;
            if (cam == null) return false;
            if (Physics.Raycast(cam.transform.position + cam.transform.forward * 0.5f, cam.transform.forward, out var hit, maxDist, ~0, QueryTriggerInteraction.Ignore))
                point = hit.point + Vector3.up * 0.5f;
            else
                point = cam.transform.position + cam.transform.forward * 15f;
            return true;
        }

        /* ---------- телепорт всех наземных коробок в точку взгляда (работает с клиента) ---------- */

        internal enum BoxTpMode { Scatter, Exact, Stack }
        internal static BoxTpMode BoxMode = BoxTpMode.Scatter;

        internal static void TeleportBoxesToAim()
        {
            if (!Ready(out var gd)) return;
            if (!TryGetAimPoint(out var target)) { Log?.LogWarning("камера недоступна"); return; }
            var spawner = gd.GetComponent<NetworkSpawner>();
            if (spawner == null) { Log?.LogWarning("NetworkSpawner недоступен"); return; }

            var boxes = GetGroundBoxes(onlyEmpty: false, groundOnly: true);   /* склад хранит товар в стеллажах, не коробками */

            if (BoxMode == BoxTpMode.Stack)
            {
                StackBoxesGrouped(spawner, boxes, target);
                return;
            }

            int n = 0;
            foreach (var box in boxes)
            {
                Vector3 pos = BoxMode == BoxTpMode.Exact
                    ? target                                       /* точно в точку — физика раскидает */
                    : target + new Vector3(UnityEngine.Random.Range(-0.5f, 0.5f), n * 0.35f, UnityEngine.Random.Range(-0.5f, 0.5f));
                spawner.GetMoveData(box.gameObject, pos, Vector3.zero);
                n++;
            }
            Log?.LogInfo($"Телепортировано коробок к взгляду: {n} (режим {BoxMode})");
        }

        /* штабель: коробки одного productID — в свою колонку-башню (макс 6 вверх),
           при переполнении башни уходит вглубь (Z) тем же типом. Разные типы — рядом по X. */
        private static void StackBoxesGrouped(NetworkSpawner spawner, List<BoxData> boxes, Vector3 target)
        {
            const int maxHeight = 6;
            const float stepX = 0.9f, stepY = 0.7f, stepZ = 0.9f;

            /* группируем по типу товара, сохраняя порядок появления типов */
            var groups = new System.Collections.Generic.Dictionary<int, List<BoxData>>();
            var order = new List<int>();
            foreach (var box in boxes)
            {
                if (box == null) continue;
                int pid = box.productID;
                if (!groups.TryGetValue(pid, out var g)) { g = new List<BoxData>(); groups[pid] = g; order.Add(pid); }
                g.Add(box);
            }

            /* типы раскладываем по КВАДРАТНОЙ сетке по X/Z (не в длинную строку),
               каждый тип — своя клетка с башней вверх (Y, до maxHeight, дальше растёт ещё выше) */
            int cols = Mathf.Max(1, Mathf.CeilToInt(Mathf.Sqrt(order.Count)));
            int total = 0, cell = 0;
            foreach (int pid in order)
            {
                var g = groups[pid];
                int gx = cell % cols;          /* колонка в сетке */
                int gz = cell / cols;          /* ряд в сетке */
                /* шаг между клетками с запасом: ширина типа = ceil(count/maxHeight), но клетки фикс — берём 2 ширины */
                float baseX = gx * stepX * 2f;
                float baseZ = gz * stepZ * 2f;

                int i = 0;
                foreach (var box in g)
                {
                    int depth = i / maxHeight;          /* доп. ряд вглубь если башня переполнена (>6) */
                    int height = i % maxHeight;
                    /* переполнение растим по Z малым шагом (0.5), клетки разнесены на 2× — не налезёт до ~24 шт */
                    var pos = target + new Vector3(baseX, height * stepY, baseZ + depth * stepZ * 0.5f);
                    spawner.GetMoveData(box.gameObject, pos, Vector3.zero);
                    i++; total++;
                }
                cell++;
            }
            Log?.LogInfo($"Штабель: {total} коробок, {order.Count} типов в сетке {cols}×{Mathf.CeilToInt(order.Count / (float)cols)}");
        }

        /* ---------- очистка мусора и завалов (работает с клиента) ---------- */

        internal static void ClearAllTrash()
        {
            if (!Ready(out _)) return;
            int n = 0;
            foreach (var t in UnityEngine.Object.FindObjectsOfType<TrashSpawn>())
            {
                if (t == null) continue;
                t.CmdClearTrash();
                n++;
            }
            Log?.LogInfo($"Убрано мусора: {n}");
        }

        internal static void ClearAllDebris()
        {
            if (!Ready(out _)) return;
            int pieces = 0;
            foreach (var d in UnityEngine.Object.FindObjectsOfType<DemolishDebrisControl>())
            {
                if (d == null || d.debrisParentOBJ == null) continue;
                int count = d.debrisParentOBJ.transform.childCount;
                for (int i = 0; i < count; i++) { d.CmdRemoveDebris(i); pieces++; }
            }
            Log?.LogInfo($"Расчищено обломков: {pieces}");
        }

        /* ---------- автозаполнение полок назначенным товаром (работает с клиента) ---------- */

        private static int MaxPerRow(int productID, float len, float wid, float hei)
        {
            var pd = ProductListing.Instance.productsData[productID];
            if (pd == null) return 1;
            var cs = pd.colliderSize;
            int x = Mathf.Clamp(Mathf.FloorToInt(len / (cs.x * 1.1f)), 1, 100);
            int z = Mathf.Clamp(Mathf.FloorToInt(wid / (cs.z * 1.1f)), 1, 100);
            int max = x * z;
            if (pd.isStackable)
            {
                int y = Mathf.Clamp(Mathf.FloorToInt(hei / (cs.y * 1.1f)), 1, 100);
                max = x * z * y;
            }
            return max;
        }

        /* Заполняет все ряды, которым УЖЕ назначен товар (productInfoArray[i*2] >= 0), до максимума.
           DebugAdd пишет количество на полку напрямую через Cmd — коробки/игрок/деньги не нужны. */
        internal static void RefillAssignedShelves()
        {
            if (!Ready(out var gd)) return;
            var ns = gd.GetComponent<NetworkSpawner>();
            var pl = ProductListing.Instance;
            if (ns == null || ns.levelPropsOBJ == null || pl == null || pl.productsData == null)
            {
                Log?.LogWarning("NetworkSpawner/ProductListing недоступен");
                return;
            }

            if (ns.levelPropsOBJ.transform.childCount == 0) { Log?.LogWarning("levelProps пуст"); return; }
            var shelves = ns.levelPropsOBJ.transform.GetChild(0);   /* GetChild(0) = торговые полки */
            int rows = 0, shelfN = 0;
            foreach (Transform shelf in shelves)
            {
                var dc = shelf.GetComponent<Data_Container>();
                if (dc == null || dc.productInfoArray == null) continue;
                if (dc.containerClass == 69 || dc.containerClass == 99) continue;  /* склад/кассы пропускаем */

                int n = dc.productInfoArray.Length / 2;
                bool touched = false;
                for (int i = 0; i < n; i++)
                {
                    int pid = dc.productInfoArray[i * 2];
                    if (pid < 0 || pid >= pl.productsData.Length) continue;        /* ряд без назначенного товара */
                    int max = MaxPerRow(pid, dc.shelfLength, dc.shelfWidth, dc.shelfHeight);
                    if (dc.productInfoArray[i * 2 + 1] >= max) continue;           /* уже полный */
                    dc.DebugAdd(i * 2, pid, max);
                    rows++; touched = true;
                }
                if (touched) shelfN++;
            }
            Log?.LogInfo($"Пополнено рядов: {rows} на {shelfN} полках");
        }

        /* Заполняет ПУСТЫЕ ряды (pid<0) товарами, которых ещё НЕТ на полках, но есть в коробках на карте.
           Берём типы из наземных коробок → раскидываем по свободным рядам подходящего containerClass. */
        internal static void RefillNewProducts()
        {
            if (!Ready(out var gd)) return;
            var ns = gd.GetComponent<NetworkSpawner>();
            var pl = ProductListing.Instance;
            if (ns == null || ns.levelPropsOBJ == null || pl == null || pl.productsData == null) { Log?.LogWarning("недоступно"); return; }
            if (ns.levelPropsOBJ.transform.childCount == 0) return;
            var shelves = ns.levelPropsOBJ.transform.GetChild(0);

            /* уже назначенные товары (на любой полке) */
            var assigned = new System.Collections.Generic.HashSet<int>();
            foreach (Transform shelf in shelves)
            {
                var dc = shelf.GetComponent<Data_Container>();
                if (dc == null || dc.productInfoArray == null) continue;
                for (int i = 0; i < dc.productInfoArray.Length; i += 2)
                    if (dc.productInfoArray[i] >= 0) assigned.Add(dc.productInfoArray[i]);
            }

            /* кандидаты — типы из наземных коробок, которых ещё нет на полках */
            var candidates = new System.Collections.Generic.List<int>();
            var seen = new System.Collections.Generic.HashSet<int>();
            foreach (var box in GetGroundBoxes(onlyEmpty: false, groundOnly: false))
            {
                int pid = box.productID;
                if (pid < 0 || pid >= pl.productsData.Length) continue;
                if (assigned.Contains(pid) || seen.Contains(pid)) continue;
                seen.Add(pid); candidates.Add(pid);
            }

            if (candidates.Count == 0) { Log?.LogInfo("Новых товаров в коробках нет (всё уже на полках)"); return; }

            int placed = 0;
            foreach (Transform shelf in shelves)
            {
                if (candidates.Count == 0) break;
                var dc = shelf.GetComponent<Data_Container>();
                if (dc == null || dc.productInfoArray == null) continue;
                if (dc.containerClass == 69 || dc.containerClass == 99) continue;

                int n = dc.productInfoArray.Length / 2;
                for (int i = 0; i < n && candidates.Count > 0; i++)
                {
                    if (dc.productInfoArray[i * 2] >= 0) continue;   /* ряд занят */
                    /* первый кандидат, подходящий классу этой полки (а не только голова очереди) */
                    int sel = -1;
                    for (int c = 0; c < candidates.Count; c++)
                    {
                        var cpd = pl.productsData[candidates[c]];
                        if (cpd != null && cpd.productContainerClass == dc.containerClass) { sel = c; break; }
                    }
                    if (sel < 0) continue;   /* нет совместимого кандидата под эту полку */
                    int pid = candidates[sel];
                    candidates.RemoveAt(sel);
                    int max = MaxPerRow(pid, dc.shelfLength, dc.shelfWidth, dc.shelfHeight);
                    dc.DebugAdd(i * 2, pid, max);
                    placed++;
                }
            }
            Log?.LogInfo($"Размещено новых товаров: {placed} (осталось без места: {candidates.Count})");
        }

        /* ---------- массовый снос ломаемых стен + расчистка обломков ---------- */

        internal static void DemolishAllWalls()
        {
            if (!Ready(out var gd)) return;
            var dm = gd.GetComponent<DemolishableManager>();
            if (dm == null || dm.demolishableParentRootOBJ == null || dm.demolishableValues == null)
            {
                Log?.LogWarning("DemolishableManager недоступен");
                return;
            }

            int sent = 0;
            var root = dm.demolishableParentRootOBJ.transform;
            int groups = root.childCount;
            for (int p = 0; p < groups && p < dm.demolishableValues.Length; p++)
            {
                var group = root.GetChild(p);
                int items = group.childCount;
                string mask = dm.demolishableValues[p] ?? "";
                for (int w = 0; w < items; w++)
                {
                bool down = mask.Length > w && mask[w] == '1';   /* уже снесён */
                    if (down) continue;
                    dm.CmdDemolishItem(p, w);                          /* стоит demolishingCosts[p] на сервере */
                    sent++;
                }
            }
            Log?.LogInfo($"Снос стен: отправлено {sent} (сервер спишет деньги; нехватка = пропуск)");
        }

        /* ---------- защитные зоны: отбрасывать подходящих игроков ---------- */

        internal static bool DeliveryZoneEnabled;        /* зона доставки коробок (merchandiseSpawnpoint) */
        internal static float DeliveryZoneRadius = 4f;
        private static float _mpAccum;

        /* центр зоны доставки коробок (для защиты и визуализации); false если недоступна */
        internal static bool TryDeliveryCenter(out Vector3 center)
        {
            center = Vector3.zero;
            var gd = GameData.Instance;
            var mb = gd != null ? gd.GetComponent<ManagerBlackboard>() : null;
            if (mb == null || mb.merchandiseSpawnpoint == null) return false;
            center = mb.merchandiseSpawnpoint.transform.position;
            return true;
        }

        /* вызывать каждый кадр из Plugin.Update. ВАЖНО: гейт isBeingPushed стоит на клиенте-получателе
           ВНУТРИ Rpc и гасит лишь визуальную корутину — сетевой трафик летит на КАЖДЫЙ вызов.
           Поэтому троттлим до ~2/с (толчок длится 1.5с, чаще бессмысленно и флудит сеть). */
        internal static void TickZoneProtection()
        {
            if (!NetworkClient.active || !DeliveryZoneEnabled) return;
            _mpAccum += Time.deltaTime;
            if (_mpAccum < 0.5f) return;
            _mpAccum = 0f;

            if (TryDeliveryCenter(out var dc))
                PushFromZone(dc, DeliveryZoneRadius);
        }

        private static void PushFromZone(Vector3 center, float radius)
        {
            float r2 = radius * radius;
            foreach (var poc in GetPlayers())
            {
                if (poc == null || poc.isLocalPlayer) continue;
                var pos = poc.transform.position;
                if ((pos - center).sqrMagnitude > r2) continue;

                var pn = poc.GetComponent<PlayerNetwork>();
                if (pn == null) continue;
                var dir = pos - center; dir.y = 0.3f;           /* выталкиваем наружу от центра */
                if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
                pn.PushPlayerFromDebtCollector(dir.normalized);
            }
        }

        /* ---------- автопробив касс ----------
           Пробивает товары всех покупателей на обычных кассах и завершает оплату.
           ProductCheckoutSpawn.CmdAddProductValueToCheckout() [reqAuth=false] — скан товара,
           Data_Container.CmdReceivePayment(0) [reqAuth=false] — финал (деньги в кассу, покупатель уходит).
           Запуск через корутину (нужна задержка между сканом и оплатой, чтобы сумма накопилась). */
        internal static void AutoCheckout()
        {
            if (!Ready(out _) || CoroutineRunner == null) return;
            CoroutineRunner(AutoCheckoutRoutine());
        }

        private static System.Collections.IEnumerator AutoCheckoutRoutine()
        {
            /* все кассовые товары на ленте, сгруппированные по кассе */
            var products = UnityEngine.Object.FindObjectsOfType<ProductCheckoutSpawn>();
            var byReg = new System.Collections.Generic.Dictionary<GameObject, List<ProductCheckoutSpawn>>();
            foreach (var p in products)
            {
                if (p == null || !p.isFinished) continue;
                var reg = p.NetworkcheckoutOBJ;                   /* getter перерезолвит syncvar (сырое поле может быть null) */
                if (reg == null) continue;
                if (!byReg.TryGetValue(reg, out var l)) { l = new List<ProductCheckoutSpawn>(); byReg[reg] = l; }
                l.Add(p);
            }

            if (byReg.Count == 0) { Log?.LogInfo("Автопробив: товаров на кассах нет"); yield break; }

            int regs = 0;
            foreach (var kv in byReg)
            {
                var dc = kv.Key.GetComponent<Data_Container>();
                if (dc == null) continue;

                foreach (var p in kv.Value)
                    if (p != null) p.CmdAddProductValueToCheckout();   /* скан каждого товара */

                regs++;
                /* ждём чтобы сервер обработал сканы и накопил checkoutProductValue */
                yield return new WaitForSeconds(0.4f);
                dc.CmdReceivePayment(0f);                                /* финал: деньги в кассу */
            }
            Log?.LogInfo($"Автопробив: обработано касс {regs}");
        }

        /* ---------- толчок-догон: гнать игрока/NPC к точке взгляда тактами (гостевой аналог ТП) ---------- */

        /* автогон игрока к точке взгляда: толкаем тактами пока не дойдёт.
           Игрок: ~4.5ю/такт, гейт isBeingPushed ~1.5с. Стоп при прибытии ИЛИ проскоке (дистанция выросла). */
        /* направление к цели В ОБХОД стен через NavMesh (по нему ходят NPC).
           Возвращает направление на следующий угол маршрута; fallback — прямое направление. */
        internal static Vector3 PathDir(Vector3 from, Vector3 to)
        {
            var fallback = to - from;
            if (UnityEngine.AI.NavMesh.SamplePosition(from, out var sFrom, 2f, UnityEngine.AI.NavMesh.AllAreas)
                && UnityEngine.AI.NavMesh.SamplePosition(to, out var sTo, 2f, UnityEngine.AI.NavMesh.AllAreas))
            {
                var path = new UnityEngine.AI.NavMeshPath();
                if (UnityEngine.AI.NavMesh.CalculatePath(sFrom.position, sTo.position, UnityEngine.AI.NavMesh.AllAreas, path)
                    && path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete    /* partial = упёрся в стену, не ведём в тупик */
                    && path.corners.Length >= 2)
                {
                    /* corners[0] = старт, corners[1] = следующий узел обхода */
                    return path.corners[1] - from;
                }
            }
            return fallback;   /* NavMesh не покрыл — толкаем напрямую */
        }

        internal static System.Collections.IEnumerator DragPlayerToAimRoutine(PlayerObjectController poc)
        {
            if (poc == null || !TryGetAimPoint(out var target)) yield break;
            var pn = poc.GetComponent<PlayerNetwork>();
            if (pn == null) yield break;

            const float arrive = 2f;        /* считаем что дошёл */
            const int maxTicks = 15;
            float prevDist = float.MaxValue;
            for (int t = 0; t < maxTicks; t++)
            {
                if (poc == null) yield break;
                var flat = poc.transform.position; flat.y = target.y;
                float dist = Vector3.Distance(flat, target);
                if (dist <= arrive) break;
                if (dist > prevDist + 0.5f) break;   /* проскочил/удаляется — прекращаем толчки */
                prevDist = dist;

                var dir = PathDir(poc.transform.position, target); dir.y = 0.15f;   /* обход стен */
                pn.PushPlayerFromDebtCollector(dir.normalized);
                yield return new WaitForSeconds(1.6f);   /* ждём окончания гейта isBeingPushed */
            }
            Log?.LogInfo($"Догон {poc.PlayerName} к взгляду завершён");
        }

        /* автогон NPC к точке взгляда: ~9.8ю/такт. Стоп при прибытии ИЛИ проскоке. */
        internal static System.Collections.IEnumerator DragNpcToAimRoutine(NPC_Info npc)
        {
            if (npc == null || !TryGetAimPoint(out var target)) yield break;

            const float arrive = 2f;
            const int maxTicks = 12;
            float prevDist = float.MaxValue;
            for (int t = 0; t < maxTicks; t++)
            {
                if (npc == null) yield break;
                var flat = npc.transform.position; flat.y = target.y;
                float dist = Vector3.Distance(flat, target);
                if (dist <= arrive) break;
                if (dist > prevDist + 0.5f) break;   /* NPC быстрый — легко проскакивает, ловим это */
                prevDist = dist;

                var dir = PathDir(npc.transform.position, target); dir.y = 0.1f;   /* обход стен */
                npc.CmdPushAgentViaTransform(dir.normalized);
                yield return new WaitForSeconds(1.5f);   /* такт корутины PushingAgentTransform ~1.4с */
            }
        }

        /* запустить догон ближайшего NPC к взгляду */
        internal static void DragNearestNpcToAim()
        {
            if (!Ready(out _) || CoroutineRunner == null) return;
            var mgr = NPC_Manager.Instance;
            if (mgr == null || mgr.customersnpcParentOBJ == null) { Log?.LogWarning("NPC недоступны"); return; }
            if (!TryGetAimPoint(out var aim)) return;

            NPC_Info nearest = null;
            float best = float.MaxValue;
            var parent = mgr.customersnpcParentOBJ.transform;
            var camPos = Camera.main != null ? Camera.main.transform.position : aim;
            for (int i = 0; i < parent.childCount; i++)
            {
                var info = parent.GetChild(i).GetComponent<NPC_Info>();
                if (info == null) continue;
                float d = Vector3.Distance(info.transform.position, camPos);
                if (d < best) { best = d; nearest = info; }
            }
            if (nearest != null) { CoroutineRunner(DragNpcToAimRoutine(nearest)); Log?.LogInfo("Гоню ближайшего NPC к взгляду"); }
            else Log?.LogInfo("NPC рядом не найден");
        }

        /* распознать вора у любого клиента: активный дочерний объект ThiefCanvas
           (Rpc Show/HideThief переключает его на всех — надёжнее isAThief, который у гостя недостоверен) */
        internal static bool IsThief(NPC_Info info)
        {
            if (info == null) return false;
            if (info.isAThief) return true;                          /* достоверно на хосте */
            var canvas = info.transform.Find("ThiefCanvas");          /* достоверно у гостя */
            return canvas != null && canvas.gameObject.activeSelf;
        }

        /* запустить догон ближайшего ЧУЖОГО игрока к взгляду */
        internal static void DragNearestPlayerToAim()
        {
            if (!Ready(out _) || CoroutineRunner == null) return;
            if (!TryGetAimPoint(out var aim)) return;
            var camPos = Camera.main != null ? Camera.main.transform.position : aim;

            PlayerObjectController nearest = null;
            float best = float.MaxValue;
            foreach (var poc in GetPlayers())
            {
                if (poc == null || poc.isLocalPlayer) continue;
                float d = Vector3.Distance(poc.transform.position, camPos);
                if (d < best) { best = d; nearest = poc; }
            }
            if (nearest != null) { CoroutineRunner(DragPlayerToAimRoutine(nearest)); Log?.LogInfo($"Гоню {nearest.PlayerName} к взгляду"); }
            else Log?.LogInfo("Чужой игрок не найден");
        }

        /* ====================================================================
           HOST-ONLY: прямые серверные поля. У гостя бесполезны (перезатрутся
           синком), потому шлюзуем по NetworkServer.active.
        ==================================================================== */

        internal static void EndDay()
        {
            if (!Ready(out var gd)) return;
            if (!IsHost) { Log?.LogWarning("Скип дня — только host"); return; }
            /* серверная проверка требует timeOfDay > 22 && магазин закрыт */
            gd.timeOfDay = 22.5f;
            gd.CmdEndDayFromButton();
            Log?.LogInfo("Конец дня");
        }

        internal static void SetEmployeeSpeed(float factor)
        {
            if (!IsHost) return;
            var npc = NPC_Manager.Instance;
            if (npc == null) return;
            npc.extraEmployeeSpeedFactor = factor;
            try { npc.UpdateEmployeeStats(); } catch { /* не критично */ }
        }

        internal static void SetCheckoutMoney(float mult)
        {
            if (!IsHost) return;
            var npc = NPC_Manager.Instance;
            if (npc != null) npc.extraCheckoutMoney = mult;
        }

        internal static void SetMaxCustomers(int max)
        {
            if (!IsHost) return;
            if (GD != null) GD.maxCustomersNPCs = max;
        }
    }
}
