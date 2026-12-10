using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Kurumi.Save
{
    /// <summary>
    /// 存档读写。用 JSON 存在 Application.persistentDataPath/saves/slot{n}.json。
    /// 通过各 Controller 的公开接口采集和恢复状态。
    /// </summary>
    public static class SaveSystem
    {
        public const int SlotCount = 3;

        // B 侧场景初始化依赖此标志；必须在加载场景前置为 true。
        public static bool PendingRestore;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetLifecycle()
        {
            PendingRestore = false;
        }

        /// <summary>已下线、读档时要清掉的道具（A 侧 2026-12-06 取消邮件加急券）。</summary>
        public const string RetiredMailTicket = "邮件加急券";

        public static string Folder => Path.Combine(Application.persistentDataPath, "saves");

        public static string PathFor(int slot) => Path.Combine(Folder, "slot" + slot + ".json");

        private static bool IsValidSlot(int slot)
        {
            return slot >= 1 && slot <= SlotCount;
        }

        public static bool Exists(int slot)
        {
            return IsValidSlot(slot) && File.Exists(PathFor(slot));
        }

        /// <summary>删除某个槽位的存档文件。返回是否真的删掉了。</summary>
        public static bool Delete(int slot)
        {
            LastError = null;

            if (!IsValidSlot(slot))
                return Fail("非法存档槽位");
            try
            {
                string path = PathFor(slot);
                if (!File.Exists(path)) return false;
                File.Delete(path);
                return true;
            }
            catch (Exception e)
            {
                Fail("删除存档 " + slot + " 失败：" + e.Message);
                return false;
            }
        }

        /// <summary>读取存档内容，不存在或损坏返回 null。</summary>
        public static GameSaveData Peek(int slot)
        {
            if (!IsValidSlot(slot)) return null;

            try
            {
                string path = PathFor(slot);
                if (!File.Exists(path)) return null;

                string json = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(json)) return null;

                return JsonUtility.FromJson<GameSaveData>(json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Save] 读取存档失败：" + ex.Message);
                return null;
            }
        }

        /// <summary>给按钮用的显示文案。</summary>
        public static string Describe(int slot)
        {
            GameSaveData data = Peek(slot);
            if (data == null) return Exists(slot) ? "存档损坏" : "空存档";

            if (!MoneySaveCodec.TryRead(data.moneyExact, data.money, data.moneyFormat, out decimal cash))
                return "存档损坏";
            return "第 " + data.day + " 天　¥" + cash.ToString("0.00") + "　" + data.savedAt;
        }

        public static bool Save(int slot)
        {
            LastError = null;
            if (!IsValidSlot(slot)) return Fail("非法存档槽位");

            try
            {
                var stage = FindStage();
                if (stage == null) return Fail("缺少 A 侧存档协调器");
                if (!stage.CanCapture)
                    return Fail("当前无法保存，请结束阅读或打工操作");

                GameSaveData data = Capture();
                if (data == null) return Fail("无法采集游戏数据");
                if (string.IsNullOrEmpty(data.aState))
                    return Fail("A 侧快照采集失败");

                CaptureSubsystems(data);
                data.savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
                return WriteAtomic(slot, data);
            }
            catch (Exception ex)
            {
                Debug.LogError("[Save] 保存失败：" + ex);
                return Fail("保存失败：" + ex.Message);
            }
        }

        /// <summary>把 ALL IN 的运行状态一并拍进存档（Q01）。</summary>
        private static void CaptureSubsystems(GameSaveData data)
        {
            var allIn = UnityEngine.Object.FindAnyObjectByType<Kurumi.UI.AllInMode>();
            if (allIn != null && Kurumi.Core.GameMode.IsAllIn)
                data.allInState = JsonUtility.ToJson(allIn.CaptureState());

            var margin = Kurumi.Economy.MarginAccount.Instance;
            if (margin != null) data.marginState = margin.CaptureState();

            data.allModeState = Kurumi.Core.AllModeEffects.CaptureState();
            data.itemLimitState = Kurumi.Core.ItemDailyLimit.CaptureState();
            data.creditState = Kurumi.Economy.CreditEconomy.CaptureState();
            data.cardMarksState = Kurumi.Core.CardMarks.Serialize();
            var shop = ShopController.Instance;
            if (shop == null) throw new InvalidOperationException("缺少商店控制器");
            data.shopState = shop.CaptureShopState(data.day);

            var backpack = BackpackController.Instance;
            if (backpack == null)
                throw new InvalidOperationException("缺少背包控制器，无法采集临时道具效果");
            data.backpackEffectState = backpack.CaptureEffectState();

            InvestmentItemResolver invest = InvestmentItemResolver.Instance;
            if (invest != null) data.investmentState = invest.CaptureState();
        }

        /// <summary>先写临时文件，回读校验，再安全替换正式存档。</summary>
        private static bool WriteAtomic(int slot, GameSaveData data)
        {
            if (!IsValidSlot(slot)) return Fail("非法存档槽位");

            string path = PathFor(slot);
            string tmp = path + ".tmp";
            string backup = path + ".bak";

            try
            {
                // 完整校验通过后，才开始写入临时文件。
                if (!ValidateTransactionData(data, FindStage()))
                    return Fail("保存前校验失败：" + LastError);

                string json = JsonUtility.ToJson(data, true);
                Directory.CreateDirectory(Folder);
                byte[] bytes = new System.Text.UTF8Encoding(false).GetBytes(json);

                using (var stream = new FileStream(
                    tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }

                // 实际回读磁盘，不仅检查内存 JSON。
                string readback = File.ReadAllText(tmp);
                if (!string.Equals(json, readback, StringComparison.Ordinal))
                    return Fail("临时存档内容不一致");

                GameSaveData check = JsonUtility.FromJson<GameSaveData>(readback);
                if (!ValidateTransactionData(check, FindStage()))
                    return Fail("临时存档回读校验失败：" + LastError);

                // 不删除原存档；已有槽位使用原子替换并保留备份。
                if (File.Exists(path))
                    File.Replace(tmp, path, backup);
                else
                    File.Move(tmp, path);

                LastError = null;
                Debug.Log("[Save] 已安全保存到槽位 " + slot);
                return true;
            }
            catch (Exception ex)
            {
                return Fail("存档写入失败：" + ex.Message);
            }
            finally
            {
                try
                {
                    if (File.Exists(tmp)) File.Delete(tmp);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[Save] 临时文件清理失败：" + ex.Message);
                }
            }
        }

        // 主菜单没有游戏场景组件，只检查快照结构及跨模块一致性。
        private static bool ValidateSnapshotEnvelope(GameSaveData data)
        {
            try
            {
                var s = JsonUtility.FromJson<AStageSaveCoordinator.Snapshot>(data.aState);
                if (s == null || s.version != 4)
                    return Fail("A 侧快照版本非法");

                if (s.time == null || s.board == null || s.market == null || s.readers == null)
                    return Fail("A 侧快照缺少必要模块");

                if (s.time.dailyMax != data.timeMax || s.time.remaining != data.timeRemaining)
                    return Fail("行动时间数据不一致");
                if (s.time.coffeeAddedToday < 0 || s.time.coffeeAddedToday > 1)
                    return Fail("咖啡使用状态非法");
                if (s.market.day != data.day || s.readers.day != data.day)
                    return Fail("存档日期不一致");
                if (s.board.dayEndSent != data.settled || s.readers.dayEnded != data.settled)
                    return Fail("日终状态不一致");
                if (s.board.dayEndSent && !s.board.locked)
                    return Fail("日终牌阵未锁定");

                if (s.board.revealed == null || s.board.outcomes == null ||
                    s.board.revealed.Length == 0 || s.board.revealed.Length != s.board.outcomes.Length)
                    return Fail("牌阵数据非法");
                if (!IsFinite(s.board.lastOutcome)) return Fail("上一次翻牌结果非法");
                foreach (float value in s.board.outcomes)
                    if (!IsFinite(value)) return Fail("翻牌数据非法");

                if (s.market.live == null || s.market.triggeredEventIds == null ||
                    s.readers.channels == null || s.readers.waiting == null)
                    return Fail("事件或消息数据缺失");

                bool isAllIn = data.style == (int)Kurumi.Core.GameMode.Style.AllIn;
                if (s.hasAllIn != isAllIn) return Fail("ALL IN 快照模式不一致");
                if (isAllIn)
                {
                    var a = s.allIn;
                    if (a == null || !IsFinite(a.countdown) || !IsFinite(a.tickTimer) ||
                        !IsFinite(a.toastTimer) || a.countdown < 0f || a.tickTimer < 0f ||
                        a.toastTimer < 0f || a.lineIndex < 0)
                        return Fail("ALL IN 计时快照非法");
                }

                return true;
            }
            catch (Exception ex)
            {
                return Fail("A 侧快照解析失败：" + ex.Message);
            }
        }

        public static bool CanLoad(int slot, out string error)
        {
            LastError = null;
            if (!IsValidSlot(slot))
            {
                error = "非法存档槽位";
                return false;
            }

            GameSaveData data = Peek(slot);
            if (data == null)
            {
                error = "存档不存在或已损坏";
                return false;
            }

            if (!Validate(data) || !ValidateSnapshotEnvelope(data))
            {
                error = LastError ?? "存档校验失败";
                return false;
            }

            error = null;
            return true;
        }

        public static bool Load(int slot)
        {
            LastError = null;

            if (!IsValidSlot(slot))
                return Fail("非法存档槽位");
            GameSaveData data = Peek(slot);
            if (data == null)
            {
                Fail("存档不存在或已损坏");
                return false;
            }
            return Apply(data);
        }

        /// <summary>
        /// 读档前的整体校验：版本、天数、时间、金额、持仓、打工次数、背包格式。
        /// 任何一项不合法都直接拒绝，绝不把半套数据写进正在跑的局面。
        /// （A 的 AStageSaveCoordinator 也是这个顺序：先 Validate 再 Restore）
        /// </summary>
        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool IsValidMoney(string exact, float legacy, int format, bool allowZero = true)
        {
            if (!MoneySaveCodec.TryRead(exact, legacy, format, out decimal value))
                return false;
            return allowZero ? value >= 0m : value > 0m;
        }

        private static bool ValidateItemLog(string json)
        {
            if (string.IsNullOrEmpty(json)) return false;

            try
            {
                var state = JsonUtility.FromJson<Kurumi.Core.ItemUsageLog.LogState>(json);
                if (state == null || state.entries == null || state.entries.Count > 30)
                    return false;

                foreach (var entry in state.entries)
                {
                    if (entry == null || string.IsNullOrEmpty(entry.itemName) ||
                        entry.day < 0)
                        return false;

                    // 台账可以有负金额，但金额必须可安全转为 decimal。
                    if (!MoneySaveCodec.TryRead(entry.moneyExact, entry.money, entry.moneyFormat, out _))
                        return false;
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        // 按存档中的牌阵大小检查印记，保持第三轮校验。
        private static bool ValidateCardMarks(GameSaveData data)
        {
            try
            {
                var snapshot = JsonUtility.FromJson<AStageSaveCoordinator.Snapshot>(data.aState);
                if (snapshot == null || snapshot.board == null || snapshot.board.revealed == null)
                    return false;
                if (data.style != (int)Kurumi.Core.GameMode.Style.AllIn &&
                    !string.IsNullOrEmpty(data.cardMarksState))
                    return false;
                return Kurumi.Core.CardMarks.ValidateState(data.cardMarksState, snapshot.board.revealed.Length);
            }
            catch { return false; }
        }

        // 免费道具的数量不能超过背包中同类道具的总数。
        private static bool ValidateFreeBackpack(GameSaveData data)
        {
            if (data.freeBackpack == null) return true;
            var counts = new Dictionary<string, int>();
            foreach (string entry in data.backpack)
            {
                if (!data.TryParseBackpack(entry, out string name, out int count) ||
                    counts.ContainsKey(name)) return false;
                counts.Add(name, count);
            }
            var names = new HashSet<string>();
            foreach (string entry in data.freeBackpack)
            {
                if (!data.TryParseBackpack(entry, out string name, out int free) ||
                    !names.Add(name) || !counts.TryGetValue(name, out int total) || free > total)
                    return false;
            }
            return true;
        }

        public static bool Validate(GameSaveData data)
        {
            if (data == null) return Fail("存档内容为空");
            if (data.version != GameSaveData.CurrentVersion)
                return Fail("存档版本不兼容，请开启新游戏（当前 v" + GameSaveData.CurrentVersion + "）");

            var style = (Kurumi.Core.GameMode.Style)data.style;
            if (!Kurumi.Core.GameMode.IsValidMode(data.modeDays, style))
                return Fail("存档模式非法");
            if (!Kurumi.Core.GameMode.IsValidDay(data.day, data.modeDays))
                return Fail("存档日期非法");

            // 沿用现有动态时间接口，兼容 TT4 永久扩容。
            if (!TimeController.IsValidDailyMax(data.timeMax, style))
                return Fail("每日时间上限非法");
            if (data.timeRemaining < 0 || data.timeRemaining > data.timeMax)
                return Fail("剩余时间非法");
            if (data.timeRemaining == 0 && !data.settled)
                return Fail("时间耗尽但尚未完成日终");

            if (!IsValidMoney(data.moneyExact, data.money, data.moneyFormat)) return Fail("现金数据非法");
            if (!IsValidMoney(data.debtExact, data.debt, data.moneyFormat)) return Fail("债务数据非法");
            if (!IsValidMoney(data.stockPriceExact, data.stockPrice, data.moneyFormat, false)) return Fail("股价数据非法");
            if (!IsValidMoney(data.stockInitialExact, data.stockInitial, data.moneyFormat)) return Fail("股票成本数据非法");
            if (data.stockShares < 0) return Fail("持股数量非法");
            if (data.debtDay < 1 || data.debtDay > Kurumi.Core.GameMode.ToDueDay(data.modeDays))
                return Fail("债务日期非法");
            if (data.workCount < 0 || data.workCount > 2)
                return Fail("打工次数非法");

            if (data.backpackCapacity < 1) return Fail("背包容量非法");
            if (data.usedCapacity < 0 || data.usedCapacity > data.backpackCapacity)
                return Fail("背包占用非法");
            if (data.backpack == null) return Fail("缺少背包数据");

            var names = new HashSet<string>();
            foreach (string entry in data.backpack)
            {
                if (!data.TryParseBackpack(entry, out string name, out int count))
                    return Fail("背包条目格式错误");
                if (string.IsNullOrWhiteSpace(name) || count <= 0)
                    return Fail("背包道具数据非法");
                if (!names.Add(name)) return Fail("背包存在重复道具条目：" + name);
            }

            if (string.IsNullOrWhiteSpace(data.aState)) return Fail("缺少 A 侧快照");
            if (string.IsNullOrWhiteSpace(data.allModeState)) return Fail("缺少特殊效果快照");
            if (!Kurumi.Core.AllModeEffects.ValidateState(data.allModeState))
                return Fail("特殊效果快照非法");
            if (style == Kurumi.Core.GameMode.Style.AllIn && string.IsNullOrWhiteSpace(data.marginState))
                return Fail("缺少 ALL IN 贷款快照");
            if (!Kurumi.Economy.MarginAccount.ValidateState(data.marginState))
                return Fail("贷款及杠杆数据非法");
            if (!ValidateItemLog(data.itemLogState)) return Fail("道具使用台账非法");
            if (!Kurumi.Core.ItemDailyLimit.ValidateState(data.itemLimitState))
                return Fail("道具使用次数快照非法");
            if (!Kurumi.Economy.CreditEconomy.ValidateState(data.creditState))
                return Fail("信用点及阶段校验快照非法");
            if (!BackpackController.ValidateEffectState(data.backpackEffectState))
                return Fail("背包临时效果快照非法");
            if (!ValidateCardMarks(data)) return Fail("卡牌印记快照非法");
            if (!ValidateFreeBackpack(data)) return Fail("免费道具数据非法");
            if (!ShopController.ValidateShopState(data.shopState, data.day))
                return Fail("商店存档数据非法");

            return true;
        }

        private static bool Fail(string reason)
        {
            LastError = reason;
            Debug.LogWarning("[Save] 存档校验失败，已放弃读档：" + reason);
            return false;
        }

        /// <summary>最近一次失败的原因，界面拿它提示玩家（成功时清空）。</summary>
        public static string LastError { get; private set; }

        /// <summary>
        /// 读档要等新场景所有 Start 跑完再写数据，否则会被 Start 里的初始化覆盖
        /// （例如 WorkController 在 Start 里把打工次数重置成上限）。
        /// </summary>
        public static void LoadDeferred(int slot)
        {
            PendingRestore = true;
            Time.timeScale = 0f;
            var go = new GameObject("[SaveLoader]");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<SaveLoaderHost>().slot = slot;
        }

        public class SaveLoaderHost : MonoBehaviour
        {
            public int slot;

            private System.Collections.IEnumerator Start()
            {
                // 等待场景 Start 初始化，暂停实际游戏时间。
                yield return null;
                yield return null;

                bool success = false;
                try
                {
                    success = Load(slot);
                }
                catch (Exception ex)
                {
                    Fail("场景读档异常：" + ex.Message);
                    Debug.LogException(ex);
                }
                finally
                {
                    PendingRestore = false;
                }

                Time.timeScale = 1f;
                UnityEngine.Object.Destroy(gameObject);
                if (!success)
                {
                    Debug.LogError("[Save] 场景读档失败：" + (LastError ?? "未知错误"));
                    MenuReturn.LoadMainMenu(false);
                }
            }
        }

        public static int LatestSlot()
        {
            int best = 0;
            DateTime bestTime = DateTime.MinValue;
            for (int i = 1; i <= SlotCount; i++)
            {
                string path = PathFor(i);
                if (!File.Exists(path)) continue;
                if (!CanLoad(i, out _)) continue;   // Q13：按修改时间挑到的可能是坏档/旧档

                DateTime time = File.GetLastWriteTime(path);
                if (time > bestTime)
                {
                    bestTime = time;
                    best = i;
                }
            }
            return best;
        }

        /// <summary>
        /// 保存时该写哪个槽：优先第一个空槽，三个都满了才覆盖最近保存的那个。
        /// （暂停菜单的「保存进度」不再固定写槽位 1）
        /// </summary>
        public static int NextSaveSlot()
        {
            for (int i = 1; i <= SlotCount; i++)
                if (!Exists(i)) return i;

            int latest = LatestSlot();
            return latest > 0 ? latest : 1;
        }

        // ── 采集 / 还原 ────────────────────────────────────────────────

        private static GameSaveData Capture()
        {
            PlayerModel player = GameRoot.CurrentPlayer;
            if (player == null || player.Stock == null) return null;

            var data = new GameSaveData
            {
                modeDays = Kurumi.Core.GameMode.Selected,
                style = (int)Kurumi.Core.GameMode.CurrentStyle,

                day = CurrentDay(),
                moneyFormat = 1,
                money = (float)player.Money,
                moneyExact = MoneySaveCodec.Encode(player.Money),
                workCount = WorkCount(),
                stockPrice = (float)player.Stock.price,
                stockPriceExact = MoneySaveCodec.Encode(player.Stock.price),
                stockShares = player.Stock.has,
                stockInitial = (float)player.Stock.initial,
                stockInitialExact = MoneySaveCodec.Encode(player.Stock.initial),
            };

            TimeController clock = TimeController.Instance;
            if (clock == null || StockController.Instance == null ||
                WorkController.Instance == null || BackpackController.Instance == null ||
                UnityEngine.Object.FindAnyObjectByType<DebtController>() == null ||
                UnityEngine.Object.FindAnyObjectByType<Kurumi.Integration.GameBridge>() == null)
                throw new InvalidOperationException("存档所需游戏组件尚未初始化");
            if (clock != null)
            {
                data.timeRemaining = clock.Remaining;
                data.timeMax = clock.DailyMax;
            }

            DebtController debt = UnityEngine.Object.FindAnyObjectByType<DebtController>();
            if (debt != null)
            {
                data.debt = (float)debt.Debt;
                data.debtExact = MoneySaveCodec.Encode(debt.Debt);
                data.debtDay = debt.Day;
            }

            StockController trade = StockController.Instance;
            if (trade != null) data.settled = trade.SettledToday;

            foreach (BackpackItemData item in player.Backpack)
            {
                if (item == null || item.itemData == null || item.count <= 0)
                    throw new InvalidOperationException("背包存在非法道具条目");
                data.AddBackpack(item.itemData.itemName, item.count);
                if (item.freeCount < 0 || item.freeCount > item.count)
                    throw new InvalidOperationException("免费道具数量非法");
                if (item.freeCount > 0)
                    data.freeBackpack.Add(item.itemData.itemName + "|" + item.freeCount);
            }

            // 背包容量（含扩容道具加成）与实际占用、道具台账
            data.backpackCapacity = player.BackpackCapacity;
            data.usedCapacity = player.UsedCapacity;
            data.itemLogState = Kurumi.Core.ItemUsageLog.CaptureState();

            // A 侧快照（回滚备份也靠它）
            AStageSaveCoordinator stage = FindStage();
            if (stage != null && stage.CanCapture && stage.TryCaptureJson(out string aJson))
                data.aState = aJson;

            return data;
        }

        private static bool ValidateTransactionData(
            GameSaveData data,
            AStageSaveCoordinator stage)
        {
            if (!Validate(data) || !ValidateSnapshotEnvelope(data))
                return false;

            if (stage == null)
                return Fail("缺少 A 侧存档协调器");
            if (BackpackController.Instance == null)
                return Fail("缺少背包控制器");

            if (string.IsNullOrEmpty(data.aState))
                return Fail("缺少 A 侧存档数据");

            var style = (Kurumi.Core.GameMode.Style)data.style;

            // 使用存档所属模式进行校验。
            if (!stage.ValidateJson(
                data.aState,
                data.day,
                data.modeDays,
                style))
            {
                return Fail("A 侧快照校验失败");
            }

            // 检查双方日终状态是否一致。
            if (!stage.ValidateDayEnd(data.aState, data.settled))
            {
                return Fail("A、B 日终状态不一致");
            }

            var snapshot =
                JsonUtility.FromJson<AStageSaveCoordinator.Snapshot>(
                    data.aState);

            if (snapshot == null || snapshot.time == null)
                return Fail("缺少时间快照");

            // 检查双方行动时间是否一致。
            if (snapshot.time.remaining != data.timeRemaining ||
                snapshot.time.dailyMax != data.timeMax)
            {
                return Fail("A、B 行动时间数据不一致");
            }

            if (!Kurumi.Economy.MarginAccount.ValidateState(
                data.marginState))
            {
                return Fail("贷款及杠杆状态无效");
            }

            if (!Kurumi.Core.AllModeEffects.ValidateState(
                data.allModeState))
            {
                return Fail("ALL IN 特殊效果状态无效");
            }

            // 检查贷款组件。
            if ((!string.IsNullOrEmpty(data.marginState) ||
                style == Kurumi.Core.GameMode.Style.AllIn) &&
                Kurumi.Economy.MarginAccount.Instance == null)
            {
                return Fail("场景缺少贷款及杠杆组件");
            }

            // 检查待生效投资道具是否存在。
            if (!string.IsNullOrEmpty(data.investmentState))
            {
                if (InvestmentItemResolver.Instance == null)
                    return Fail("缺少投资道具处理组件");

                var dic = ItemsDic.Instance;

                var item = dic != null
                    ? dic.GetItemByName(data.investmentState)
                    : null;

                if (item == null)
                    return Fail("待生效投资道具不存在");

                if (item.effect != ItemEffect.Insurance &&
                    item.effect != ItemEffect.StopLoss &&
                    item.effect != ItemEffect.Leverage)
                {
                    return Fail("待生效投资道具类型错误");
                }
            }

            // 使用道具实际尺寸复核背包占用，不信任存档的占用数值。
            long actualUsed = 0;
            foreach (string entry in data.backpack)
            {
                if (!data.TryParseBackpack(entry, out string name, out int count))
                    return Fail("背包数据格式错误");
                if (name == RetiredMailTicket) return Fail("存档仍含已下线道具：" + name);

                var template = ItemsDic.Instance != null
                    ? ItemsDic.Instance.GetItemByName(name) : null;
                if (template == null || template.size < 0)
                    return Fail("存档道具不存在或尺寸非法：" + name);
                actualUsed += (long)template.size * count;
                if (actualUsed > data.backpackCapacity)
                    return Fail("道具实际占用超过背包容量");
            }
            if (actualUsed != data.usedCapacity)
                return Fail("背包实际占用与存档不一致");

            return true;
        }

        private static bool Apply(GameSaveData data)
        {
            PlayerModel player = GameRoot.CurrentPlayer;

            AStageSaveCoordinator stage = FindStage();
            AInteractionGate gate = FindGate();

            if (player == null || player.Stock == null ||
                stage == null || gate == null)
            {
                return Fail("游戏系统尚未完成初始化");
            }

            if (gate.IsRestoring ||
                stage.RestoreFailedIrrecoverably)
            {
                return Fail("当前无法执行读档");
            }

            GameSaveData backup;

            // 第一阶段：校验目标存档，并捕获回滚备份。
            try
            {
                if (!ValidateTransactionData(data, stage))
                    return false;

                // 不允许直接在错误模式的场景中恢复。
                if (data.modeDays != Kurumi.Core.GameMode.Selected ||
                    data.style != (int)Kurumi.Core.GameMode.CurrentStyle)
                {
                    return Fail("请返回主菜单读取不同模式的存档");
                }

                if (!stage.CanCapture)
                {
                    return Fail("请结束阅读、打工等操作后再读取存档");
                }

                backup = Capture();

                if (backup == null ||
                    string.IsNullOrEmpty(backup.aState))
                {
                    return Fail("无法建立读档前备份");
                }

                // 补全贷款、投资道具、ALL IN 特殊效果等状态。
                CaptureSubsystems(backup);

                if (!ValidateTransactionData(backup, stage))
                {
                    return Fail("读档前备份校验失败，已取消读档");
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("[Save] 读档准备失败：" + ex);

                return Fail("读档准备失败：" + ex.Message);
            }

            bool previousLock = gate.IsRestoring;

            // 第二阶段：正式执行读档。
            try
            {
                gate.SetRestoring(true);

                RestoreTransaction(data, player, stage);

                gate.SetRestoring(previousLock);

                LastError = null;

                Debug.Log(
                    "[Save] 已成功读取第 " +
                    data.day + " 天的存档");

                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError("[Save] 读档失败：" + ex);

                // 第三阶段：发生异常时恢复读档前的状态。
                try
                {
                    gate.SetRestoring(true);

                    if (stage.RestoreFailedIrrecoverably)
                    {
                        throw new InvalidOperationException(
                            "A 侧已无法安全恢复");
                    }

                    RestoreTransaction(backup, player, stage);

                    gate.SetRestoring(previousLock);

                    Debug.LogWarning(
                        "[Save] 已回滚至读档前状态");

                    return Fail("读档失败，已恢复原有进度");
                }
                catch (Exception rollbackEx)
                {
                    // 回滚也失败时，不允许继续操作残缺的游戏状态。
                    try
                    {
                        gate.SetRestoring(true);
                    }
                    catch (Exception lockEx)
                    {
                        Debug.LogError(lockEx);
                    }

                    Time.timeScale = 0f;

                    Debug.LogError(
                        "[Save] 回滚失败：" + rollbackEx);

                    return Fail(
                        "读档及回滚均失败，请返回主菜单");
                }
            }
        }

        private static void RestoreTransaction(
            GameSaveData data,
            PlayerModel player,
            AStageSaveCoordinator stage)
        {
            // 先恢复信用点和校验目标，后续资金/债务通知才能刷新正确数值。
            var markSnapshot = JsonUtility.FromJson<AStageSaveCoordinator.Snapshot>(data.aState);
            Kurumi.Core.CardMarks.Deserialize(data.cardMarksState, markSnapshot.board.revealed.Length);
            if (!Kurumi.Economy.CreditEconomy.TryRestoreState(data.creditState))
                throw new InvalidOperationException("信用点及阶段校验恢复失败");

            // 1. 恢复玩家资金、持仓、债务及背包。
            ApplyOwn(data, player);

            // 2. 恢复 ALL IN 特殊效果及其他子系统。
            ApplySubsystems(data);

            // 3. 恢复行动时间、事件、牌阵、阅读器、
            //    ALL IN 倒计时及相关界面。
            if (!stage.TryRestoreJson(
                data.aState,
                data.day,
                data.modeDays,
                (Kurumi.Core.GameMode.Style)data.style))
            {
                throw new InvalidOperationException(
                    "A 侧快照恢复失败");
            }

            // 在 A 侧恢复结束后还原使用次数；回滚也执行同一流程。
            if (!Kurumi.Core.ItemDailyLimit.TryRestoreState(data.itemLimitState))
                throw new InvalidOperationException("道具使用次数恢复失败");

            // A 侧的 freeReadsLeft 等字段已经由 A 快照恢复。
            // 此处只恢复 B 侧兼容接口的独立临时状态。
            var backpack = BackpackController.Instance;
            if (backpack == null || !backpack.TryRestoreEffectState(data.backpackEffectState))
                throw new InvalidOperationException("背包临时效果恢复失败");

            // 在所有其他子系统恢复后恢复货架，回滚也执行此流程。
            var shop = ShopController.Instance;
            if (shop == null || !shop.TryRestoreShopState(data.shopState, data.day))
                throw new InvalidOperationException("商店状态恢复失败");
        }

        private static void ApplySubsystems(GameSaveData data)
        {
            // 恢复贷款和杠杆状态。
            var margin = Kurumi.Economy.MarginAccount.Instance;

            if (margin != null)
            {
                if (string.IsNullOrEmpty(data.marginState))
                {
                    margin.ResetForNewGame();
                }
                else if (!margin.RestoreState(data.marginState))
                {
                    throw new InvalidOperationException(
                        "贷款及杠杆状态恢复失败");
                }
            }
            else if (!string.IsNullOrEmpty(data.marginState))
            {
                throw new InvalidOperationException(
                    "贷款及杠杆组件不存在");
            }

            // 恢复 ALL IN 特殊效果。
            Kurumi.Core.AllModeEffects.RestoreState(
                data.allModeState);

            // 恢复等待下一次翻牌生效的投资道具。
            var invest = InvestmentItemResolver.Instance;

            if (invest != null)
            {
                if (!invest.TryRestoreState(data.investmentState))
                {
                    throw new InvalidOperationException(
                        "投资道具状态恢复失败");
                }
            }
            else if (!string.IsNullOrEmpty(data.investmentState))
            {
                throw new InvalidOperationException(
                    "投资道具处理组件不存在");
            }

            // ALL IN 倒计时由 A 侧快照统一恢复。
            // 此处不再重复调用 AllInMode.RestoreState。
        }

        /// <summary>
        /// 只恢复 B 自己负责的数据。刻意不碰 TimeController：
        /// 时间属于 A 快照，用 ResetDay/TrySpend 写会触发 DayStarted/TimeSpent，把日初和事件重演一遍。
        /// </summary>
        private static void ApplyOwn(GameSaveData data, PlayerModel player)
        {
            ApplyDay(data.day, data.settled);

            player.Money = data.ExactMoney;
            player.Stock.price = data.ExactStockPrice;
            player.Stock.has = data.stockShares;
            player.Stock.initial = data.ExactStockInitial;
            // 使用 PlayerModel 的公开 setter 通知持仓界面刷新。
            player.Stock = player.Stock;

            StockController trade = StockController.Instance;
            if (trade != null) trade.RestoreSettled(data.settled);

            DebtController debt = UnityEngine.Object.FindAnyObjectByType<DebtController>();
            if (debt != null) debt.RestoreState(data.ExactDebt, data.debtDay);

            WorkController work = WorkController.Instance;
            if (work != null) work.RestoreWorkCount(data.workCount);

            player.Backpack.Clear();
            ItemsDic dic = ItemsDic.Instance;
            if (data.backpack != null)
            {
                foreach (string entry in data.backpack)
                {
                    if (!data.TryParseBackpack(entry, out string itemName, out int count)) continue;

                    // 已下线的道具：旧存档里可能还带着，读档时直接丢弃，避免白占道具栏
                    if (itemName == RetiredMailTicket)
                    {
                        Debug.Log("[Save] 丢弃已下线道具：" + itemName + " x" + count);
                        continue;
                    }

                    ItemData template = dic != null ? dic.GetItemByName(itemName) : null;
                    if (template == null)
                    {
                        Debug.LogWarning("[Save] 存档里的道具找不到：" + itemName);
                        continue;
                    }

                    player.Backpack.Add(new BackpackItemData(template, count, data.GetFreeCount(itemName)));
                }
            }

            player.BackpackCapacity = data.backpackCapacity >= 1
                ? data.backpackCapacity
                : PlayerModel.DefaultCapacity;
            // 该数值已通过资源尺寸与数量复核。
            player.UsedCapacity = data.usedCapacity;

            Kurumi.Core.ItemUsageLog.RestoreState(data.itemLogState);

            BackpackController.Instance?.NotifyBackpackRestored();
        }

        private static AStageSaveCoordinator FindStage() =>
            UnityEngine.Object.FindAnyObjectByType<AStageSaveCoordinator>();

        private static AInteractionGate FindGate() =>
            UnityEngine.Object.FindAnyObjectByType<AInteractionGate>();

        private static int CurrentDay()
        {
            var bridge = UnityEngine.Object.FindAnyObjectByType<Kurumi.Integration.GameBridge>();
            return bridge != null ? bridge.CurrentDay : 1;
        }

        private static int WorkCount()
        {
            WorkController work = WorkController.Instance;
            return work != null ? work.WorkCount : 0;
        }

        /// <summary>直接写 ledger.Day，然后手动发一次 NewDayStarted，让天数 UI 刷新。</summary>
        private static void ApplyDay(int day)
        {
            ApplyDay(day, false);
        }

        private static void ApplyDay(int day, bool settled)
        {
            var bridge = UnityEngine.Object.FindAnyObjectByType<Kurumi.Integration.GameBridge>();
            if (bridge == null)
                throw new InvalidOperationException("缺少 GameBridge，无法恢复日期");

            bridge.RestoreDayState(day, settled);
        }
    }
}
