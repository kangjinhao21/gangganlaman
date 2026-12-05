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

        public static string Folder => Path.Combine(Application.persistentDataPath, "saves");

        public static string PathFor(int slot) => Path.Combine(Folder, "slot" + slot + ".json");

        public static bool Exists(int slot) => File.Exists(PathFor(slot));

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
                if (data.timeMax <= 0) data.timeMax = 10;
                if (data.backpack == null) data.backpack = new List<string>();
                return data;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Save] 读取存档 " + slot + " 失败：" + e.Message);
                return null;
            }
        }

        /// <summary>给按钮用的显示文案。</summary>
        public static string Describe(int slot)
        {
            GameSaveData data = Peek(slot);
            if (data == null) return "空存档";

            return "第 " + data.day + " 天　¥" + data.money.ToString("0.00") + "　" + data.savedAt;
        }

        public static bool Save(int slot)
        {
            GameSaveData data = Capture();
            if (data == null)
            {
                Debug.LogWarning("[Save] 没有找到可以保存的游戏数据。");
                return false;
            }

            try
            {
                Directory.CreateDirectory(Folder);
                data.savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
                File.WriteAllText(PathFor(slot), JsonUtility.ToJson(data, true), new System.Text.UTF8Encoding(false));
                Debug.Log("[Save] 已保存到槽位 " + slot + "：" + PathFor(slot));
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Save] 保存失败：" + e.Message);
                return false;
            }
        }

        public static bool Load(int slot)
        {
            GameSaveData data = Peek(slot);
            if (data == null) return false;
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

            if (data.version <= 0 || data.version > GameSaveData.CurrentVersion)
                return Fail("存档版本 " + data.version + " 不受支持（当前 " + GameSaveData.CurrentVersion + "）");

            if (data.day < 1 || data.day > 7) return Fail("天数 " + data.day + " 越界");
            if (data.timeMax < 1 || data.timeMax > 10) return Fail("每日时间上限 " + data.timeMax + " 越界");
            if (data.timeRemaining < 0 || data.timeRemaining > data.timeMax)
                return Fail("剩余时间 " + data.timeRemaining + " 不在 0~" + data.timeMax + " 之间");

            if (data.money < 0f) return Fail("现金为负：" + data.money);
            if (data.debt < 0f) return Fail("债务为负：" + data.debt);
            if (data.debtDay < 1 || data.debtDay > 7) return Fail("债务天数 " + data.debtDay + " 越界");
            if (data.workCount < 0 || data.workCount > 2) return Fail("打工次数 " + data.workCount + " 越界");
            if (data.stockPrice <= 0f) return Fail("股价 " + data.stockPrice + " 非正数");
            if (data.stockShares < 0) return Fail("持股数 " + data.stockShares + " 为负");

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
            Debug.LogWarning("[Save] 存档校验失败，已放弃读档：" + reason);
            return false;
        }

        /// <summary>
        /// 读档要等新场景所有 Start 跑完再写数据，否则会被 Start 里的初始化覆盖
        /// （例如 WorkController 在 Start 里把打工次数重置成上限）。
        /// </summary>
        public static void LoadDeferred(int slot)
        {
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

            return data;
        }

        private static bool Apply(GameSaveData data)
        {
            if (!Validate(data)) return false;

            PlayerModel player = GameRoot.CurrentPlayer;
            if (player == null)
            {
                Debug.LogWarning("[Save] 场景还没初始化（GameRoot 没有 PlayerModel），无法读档。");
                return false;
            }

            // 1. 天数（GameBridge 的 ledger.Day 是 private set）
            ApplyDay(data.day);

            // 2. 时间：ResetDay 会把 Remaining 拉满，再倒着扣回存档值
            TimeController clock = TimeController.Instance;
            if (clock != null)
            {
                clock.ResetDay(Mathf.Max(1, data.timeMax));
                int spend = clock.Remaining - data.timeRemaining;
                if (spend > 0) clock.TrySpend(spend);
            }

            // 3. 经济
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

            // 4. 背包
            player.Backpack.Clear();
            ItemsDic dic = ItemsDic.Instance;
            foreach (string entry in data.backpack)
            {
                if (!data.TryParseBackpack(entry, out string itemName, out int count)) continue;

                ItemData template = dic != null ? dic.GetItemByName(itemName) : null;
                if (template == null)
                {
                    Debug.LogWarning("[Save] 存档里的道具找不到：" + itemName);
                    continue;
                }

                player.Backpack.Add(new BackpackItemData(template, count));
            }
            BackpackController.Instance?.NotifyBackpackRestored();

            Debug.Log("[Save] 已读档：第 " + data.day + " 天，现金 " + data.money.ToString("0.00"));
            return true;
        }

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
            var bridge = UnityEngine.Object.FindAnyObjectByType<Kurumi.Integration.GameBridge>();
            if (bridge == null) return;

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
