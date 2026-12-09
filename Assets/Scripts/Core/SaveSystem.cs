using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace Kurumi.Save
{
    /// <summary>
    /// 存档读写。用 JSON 存在 Application.persistentDataPath/saves/slot{n}.json。
    /// 只依赖各 Controller 的公开接口；少数 private set 的字段（GameBridge 的天数）用反射兜底。
    /// </summary>
    public static class SaveSystem
    {
        public const int SlotCount = 3;

        /// <summary>已下线、读档时要清掉的道具（A 侧 2026-12-06 取消邮件加急券）。</summary>
        public const string RetiredMailTicket = "邮件加急券";

        public static string Folder => Path.Combine(Application.persistentDataPath, "saves");

        public static string PathFor(int slot) => Path.Combine(Folder, "slot" + slot + ".json");

        public static bool Exists(int slot) => File.Exists(PathFor(slot));

        /// <summary>删除某个槽位的存档文件。返回是否真的删掉了。</summary>
        public static bool Delete(int slot)
        {
            LastError = null;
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
            try
            {
                string path = PathFor(slot);
                if (!File.Exists(path)) return null;

                GameSaveData data = JsonUtility.FromJson<GameSaveData>(File.ReadAllText(path));
                if (data == null) return null;

                if (string.IsNullOrEmpty(data.savedAt)) data.savedAt = "未知时间";
                if (data.timeMax <= 0) data.timeMax = 12;
                if (data.backpack == null) data.backpack = new List<string>();

                Migrate(data);
                return data;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Save] 读取存档 " + slot + " 失败：" + e.Message);
                return null;
            }
        }

        /// <summary>
        /// 旧版本存档向上迁移。只补新字段的默认值，不改动已有数据。
        /// v4 → v5：背包容量/占用、道具台账、ALL IN 长期效果字段都是后加的，缺省即合法。
        /// </summary>
        private static void Migrate(GameSaveData data)
        {
            if (data == null) return;
            if (data.version > GameSaveData.CurrentVersion) return;

            if (data.version < 5)
            {
                if (data.backpackCapacity < 1) data.backpackCapacity = PlayerModel.DefaultCapacity;
                if (data.usedCapacity < 0) data.usedCapacity = 0;
                if (data.itemLogState == null) data.itemLogState = "";
                if (data.allModeState == null) data.allModeState = "";
                data.version = 5;
                Debug.Log("[Save] 已把 v" + 4 + " 存档迁移到 v5（补默认值）");
            }
        }

        /// <summary>给按钮用的显示文案。</summary>
        public static string Describe(int slot)
        {
            GameSaveData data = Peek(slot);
            if (data == null) return "空存档";

            return "第 " + data.day + " 天　?" + data.money.ToString("0.00") + "　" + data.savedAt;
        }

        public static bool Save(int slot)
        {
            LastError = null;

            // 0. A 侧快照：A 只负责"能不能拍"和"拍出来是什么"，文件读写仍在这里。
            AStageSaveCoordinator stage = FindStage();
            if (stage == null)
            {
                Fail("场景里没有 AStateSystem（AStageSaveCoordinator），无法保证 A 侧数据一致");
                return false;
            }

            if (!stage.CanCapture)
            {
                Fail("当前不是可保存状态（详情窗口 / 阅读中 / 打工演出中 / 读档中），请先退回桌面再保存");
                return false;
            }

            if (!stage.TryCaptureJson(out string aJson))
            {
                Fail("A 侧快照失败，已取消保存");
                return false;
            }

            GameSaveData data = Capture();
            if (data == null)
            {
                Debug.LogWarning("[Save] 没有找到可以保存的游戏数据。");
                return false;
            }

            data.aState = aJson;
            data.modeDays = Kurumi.Core.GameMode.Selected;
            data.style = (int)Kurumi.Core.GameMode.CurrentStyle;
            CaptureSubsystems(data);

            data.savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            return WriteAtomic(slot, data);
        }

        /// <summary>
        /// 读档前先问一句"这个槽能不能读"，用来在界面上禁用/标注旧版存档，
        /// 避免先重载场景、再在加载器里静默失败（玩家只看到回到第一天的画面）。
        /// </summary>
        /// <summary>把 ALL IN 的运行状态一并拍进存档（Q01）。</summary>
        private static void CaptureSubsystems(GameSaveData data)
        {
            var allIn = UnityEngine.Object.FindAnyObjectByType<Kurumi.UI.AllInMode>();
            if (allIn != null && Kurumi.Core.GameMode.IsAllIn)
                data.allInState = JsonUtility.ToJson(allIn.CaptureState());

            var margin = Kurumi.Economy.MarginAccount.Instance;
            if (margin != null) data.marginState = margin.CaptureState();

            data.allModeState = Kurumi.Core.AllModeEffects.CaptureState();

            InvestmentItemResolver invest = InvestmentItemResolver.Instance;
            if (invest != null) data.investmentState = invest.CaptureState();
        }

        /// <summary>
        /// Q12：先写临时文件 + 回读自检，再备份旧档、替换正式文件。
        /// 直接覆盖写在断电/杀进程时会留下半截 JSON，那才是玩家真正会丢档的原因。
        /// </summary>
        private static bool WriteAtomic(int slot, GameSaveData data)
        {
            string json = JsonUtility.ToJson(data, true);

            GameSaveData check = JsonUtility.FromJson<GameSaveData>(json);
            if (check == null || !Validate(check))
                return Fail("保存前自检没通过：" + (LastError ?? "数据不合法"));

            try
            {
                Directory.CreateDirectory(Folder);
                string path = PathFor(slot);
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, json, new System.Text.UTF8Encoding(false));

                if (File.Exists(path)) File.Copy(path, path + ".bak", true);
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);

                Debug.Log("[Save] 已保存到槽位 " + slot + "：" + path);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Save] 保存失败：" + e.Message);
                return false;
            }
        }

        public static bool CanLoad(int slot, out string error)
        {
            GameSaveData data = Peek(slot);
            if (data == null)
            {
                error = "存档不存在或已损坏";
                return false;
            }

            if (!Validate(data))
            {
                error = LastError ?? "存档数据不合法";
                return false;
            }

            if (string.IsNullOrEmpty(data.aState))
            {
                error = "旧版存档不含 A 侧数据（v1），无法安全读取，请开新档";
                return false;
            }

            if (!Kurumi.Economy.MarginAccount.ValidateState(data.marginState))
            {
                error = "存档里的贷款 / 杠杆状态已损坏";
                return false;
            }

            if (!Kurumi.Core.AllModeEffects.ValidateState(data.allModeState))
            {
                error = "存档里的 ALL IN 道具状态已损坏";
                return false;
            }

            error = null;
            return true;
        }

        public static bool Load(int slot)
        {
            LastError = null;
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
        public static bool Validate(GameSaveData data)
        {
            if (data == null) return Fail("存档内容为空");

            if (data.version != GameSaveData.CurrentVersion)
                return Fail("存档版本不兼容，请开启新游戏。");

            if (!Kurumi.Core.GameMode.IsValidMode(data.modeDays, (Kurumi.Core.GameMode.Style)data.style))
                return Fail("存档模式非法：" + data.modeDays + " 天 / 风格 " + data.style);

            if (!Kurumi.Core.GameMode.IsValidDay(data.day, data.modeDays))
                return Fail("第 " + data.day + " 天超出 " + Kurumi.Core.GameMode.Label(data.modeDays) + " 模式的合法范围");
            if (data.timeMax != 12) return Fail("每日时间上限 " + data.timeMax + " 不符合要求");
            if (data.timeRemaining < 0 || data.timeRemaining > data.timeMax)
                return Fail("剩余时间 " + data.timeRemaining + " 不在 0~" + data.timeMax + " 之间");

            if (data.money < 0f) return Fail("现金为负：" + data.money);
            if (data.debt < 0f) return Fail("债务为负：" + data.debt);
            if (data.debtDay < 1 || data.debtDay > Kurumi.Core.GameMode.ToDueDay(data.modeDays))
                return Fail("债务天数 " + data.debtDay + " 越界");
            if (data.workCount < 0 || data.workCount > 2) return Fail("打工次数 " + data.workCount + " 越界");
            if (data.stockPrice <= 0f) return Fail("股价 " + data.stockPrice + " 非正数");
            if (data.stockShares < 0) return Fail("持股数 " + data.stockShares + " 为负");
            if (data.backpackCapacity < 1) return Fail("背包容量 " + data.backpackCapacity + " 非法");
            if (data.usedCapacity < 0 || data.usedCapacity > data.backpackCapacity)
                return Fail("背包占用 " + data.usedCapacity + " 超出容量 " + data.backpackCapacity);

            if (data.backpack != null)
            {
                foreach (string entry in data.backpack)
                {
                    if (!data.TryParseBackpack(entry, out string name, out int count) || count <= 0)
                        return Fail("背包条目格式错误：" + entry);
                    if (string.IsNullOrEmpty(name)) return Fail("背包条目缺少道具名：" + entry);
                }
            }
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
        /// <summary>这次进游戏场景是读档，别把 A/B 静态状态当新局清掉。</summary>
        public static bool PendingRestore;

        public static void LoadDeferred(int slot)
        {
            PendingRestore = true;
            var go = new GameObject("[SaveLoader]");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<SaveLoaderHost>().slot = slot;
        }

        public class SaveLoaderHost : MonoBehaviour
        {
            public int slot;

            private System.Collections.IEnumerator Start()
            {
                yield return null;
                yield return null;
                Load(slot);
                PendingRestore = false;
                UnityEngine.Object.Destroy(gameObject);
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
            if (player == null) return null;

            var data = new GameSaveData
            {
                day = CurrentDay(),
                money = (float)player.Money,
                workCount = WorkCount(),
                stockPrice = (float)player.Stock.price,
                stockShares = player.Stock.has,
                stockInitial = (float)player.Stock.initial,
            };

            TimeController clock = TimeController.Instance;
            if (clock != null)
            {
                data.timeRemaining = clock.Remaining;
                data.timeMax = clock.DailyMax;
            }

            DebtController debt = UnityEngine.Object.FindAnyObjectByType<DebtController>();
            if (debt != null)
            {
                data.debt = (float)debt.Debt;
                data.debtDay = debt.Day;
            }

            StockController trade = StockController.Instance;
            if (trade != null) data.settled = trade.SettledToday;

            foreach (BackpackItemData item in player.Backpack)
            {
                if (item == null || item.itemData == null || item.count <= 0) continue;
                data.AddBackpack(item.itemData.itemName, item.count);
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

        private static bool Apply(GameSaveData data)
        {
            if (!Validate(data)) return false;

            // Q01：先把模式恢复回存档里的那一档，否则场景里的初始化会按当前选择跑
            if (!Kurumi.Core.GameMode.TryRestoreRunMode(data.modeDays, (Kurumi.Core.GameMode.Style)data.style))
                return Fail("存档里的模式无法恢复");

            PlayerModel player = GameRoot.CurrentPlayer;
            if (player == null)
            {
                Debug.LogWarning("[Save] 场景还没初始化（GameRoot 没有 PlayerModel），无法读档。");
                return false;
            }

            // ── A 侧快照先行校验：天数必须和 B 侧存档一致，否则说明写坏了 ──
            AStageSaveCoordinator stage = FindStage();
            if (stage == null) return Fail("场景里没有 AStateSystem（AStageSaveCoordinator），无法安全读档");
            if (string.IsNullOrEmpty(data.aState)) return Fail("存档缺少 A 侧快照（v1 旧存档），请开新档");
            if (!stage.ValidateJson(data.aState, data.day))
                return Fail("A 侧快照非法，或与存档天数 " + data.day + " 不一致");

            // ── 回滚用备份（B 侧数据 + A 侧快照）──
            GameSaveData backup = Capture();

            AInteractionGate gate = FindGate();
            if (gate != null) gate.SetRestoring(true);

            try
            {
                // 1. B 侧数据（时间不再用 ResetDay/TrySpend 重演，全部交给 A 快照）
                ApplyOwn(data, player);

                // 2. A 侧数据（时间 / 牌阵 / 市场事件 / 阅读器，直接写状态不发事件）
                if (!stage.TryRestoreJson(data.aState, data.day))
                {
                    Debug.LogWarning("[Save] A 侧恢复失败，回滚双方数据…");

                    if (backup != null)
                    {
                        ApplyOwn(backup, player);
                        if (!string.IsNullOrEmpty(backup.aState)) stage.TryRestoreJson(backup.aState, backup.day);
                    }

                    Debug.LogWarning("[Save] 读档失败，已回滚到读档前的状态。");
                    return false;
                }

                // 3. ALL IN 子系统（Q01 / Q10 / Q11）
                ApplySubsystems(data);

                Debug.Log("[Save] 已读档：第 " + data.day + " 天，现金 " + data.money.ToString("0.00"));
                return true;
            }
            finally
            {
                if (gate != null) gate.SetRestoring(false);
            }
        }

        private static void ApplySubsystems(GameSaveData data)
        {
            var margin = Kurumi.Economy.MarginAccount.Instance;
            if (margin != null) margin.RestoreState(data.marginState);

            Kurumi.Core.AllModeEffects.RestoreState(data.allModeState);

            InvestmentItemResolver invest = InvestmentItemResolver.Instance;
            if (invest != null) invest.TryRestoreState(data.investmentState);

            var allIn = UnityEngine.Object.FindAnyObjectByType<Kurumi.UI.AllInMode>();
            if (allIn != null && Kurumi.Core.GameMode.IsAllIn && !string.IsNullOrEmpty(data.allInState))
            {
                try
                {
                    var state = JsonUtility.FromJson<Kurumi.UI.AllInMode.State>(data.allInState);
                    if (allIn.ValidateState(state)) allIn.RestoreState(state);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[Save] ALL IN 状态恢复失败：" + e.Message);
                }
            }
        }

        /// <summary>
        /// 只恢复 B 自己负责的数据。刻意不碰 TimeController：
        /// 时间属于 A 快照，用 ResetDay/TrySpend 写会触发 DayStarted/TimeSpent，把日初和事件重演一遍。
        /// </summary>
        private static void ApplyOwn(GameSaveData data, PlayerModel player)
        {
            ApplyDay(data.day, data.settled);

            player.Money = (decimal)data.money;
            player.Stock.price = (decimal)data.stockPrice;
            player.Stock.has = data.stockShares;
            player.Stock.initial = (decimal)data.stockInitial;

            StockController trade = StockController.Instance;
            if (trade != null) trade.RestoreSettled(data.settled);

            DebtController debt = UnityEngine.Object.FindAnyObjectByType<DebtController>();
            if (debt != null) debt.RestoreState((decimal)data.debt, data.debtDay);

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

                    player.Backpack.Add(new BackpackItemData(template, count));
                }
            }

            player.BackpackCapacity = data.backpackCapacity >= 1
                ? data.backpackCapacity
                : PlayerModel.DefaultCapacity;
            player.UsedCapacity = Math.Max(0, data.usedCapacity);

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
            if (bridge == null) return;

            bridge.RestoreDayState(day, settled);
            if (true) return;

            FieldInfo ledgerField = bridge.GetType().GetField("ledger", BindingFlags.Instance | BindingFlags.NonPublic);
            object ledger = ledgerField?.GetValue(bridge);
            if (ledger == null) return;

            PropertyInfo dayProperty = ledger.GetType().GetProperty("Day");
            FieldInfo dayField = ledger.GetType().GetField("<Day>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
            if (dayField != null) dayField.SetValue(ledger, day);
            else if (dayProperty != null) dayProperty.SetValue(ledger, day);

            FieldInfo startedEvent = bridge.GetType().GetField("NewDayStarted", BindingFlags.Instance | BindingFlags.NonPublic);
            (startedEvent?.GetValue(bridge) as Action<int>)?.Invoke(day);
        }
    }
}
