using System;
using System.Collections.Generic;

namespace Kurumi.Save
{
    /// <summary>存档数据。新存档使用无损 decimal 字符串，旧 float 字段保留兼容。</summary>
    [Serializable]
    public class GameSaveData
    {
        // 保留 v9；新增字段向后兼容旧 v9。
        public const int CurrentVersion = 9;
        public int version = CurrentVersion;
        public string savedAt = "";

        public int day = 1;
        public int modeDays = 7;
        public int style = 0;
        public int timeRemaining = 12;
        public int timeMax = 12;
        public int workCount = 2;
        public bool settled;

        // 0 = 旧 v9，1 = 无损金额格式（四个字段均须有效）。
        public int moneyFormat;
        public string moneyExact = "";
        public string debtExact = "";
        public string stockPriceExact = "";
        public string stockInitialExact = "";

        public decimal ExactMoney => MoneySaveCodec.Read(moneyExact, money, moneyFormat);
        public decimal ExactDebt => MoneySaveCodec.Read(debtExact, debt, moneyFormat);
        public decimal ExactStockPrice => MoneySaveCodec.Read(stockPriceExact, stockPrice, moneyFormat);
        public decimal ExactStockInitial => MoneySaveCodec.Read(stockInitialExact, stockInitial, moneyFormat);

        public float money = 1000f;
        public float debt = 1900f;
        public int debtDay = 1;
        public float stockPrice = 100f;
        public int stockShares;
        public float stockInitial = 100f;
        public int backpackCapacity = 64;
        public int usedCapacity;
        public List<string> backpack = new List<string>();

        public string aState = "";
        public string allInState = "";
        public string marginState = "";
        public string allModeState = "";
        public string investmentState = "";
        public string itemLogState = "";
        public string itemLimitState = "";
        public string creditState = "";
        public string backpackEffectState = "";
        public string cardMarksState = "";

        // 商店库存和当日刷新次数。
        public string shopState = "";
        // 免费道具，格式：道具名称|免费数量。
        public List<string> freeBackpack = new List<string>();

        public int GetFreeCount(string itemName)
        {
            if (freeBackpack == null) return 0;
            foreach (string entry in freeBackpack)
            {
                if (TryParseBackpack(entry, out string name, out int count) && name == itemName)
                    return count;
            }
            return 0;
        }

        public void AddBackpack(string itemName, int count)
        {
            backpack.Add(itemName + "|" + count);
        }

        public bool TryParseBackpack(string entry, out string itemName, out int count)
        {
            itemName = null;
            count = 0;
            if (string.IsNullOrEmpty(entry)) return false;
            int split = entry.LastIndexOf('|');
            if (split <= 0) return false;
            itemName = entry.Substring(0, split);
            return int.TryParse(entry.Substring(split + 1), out count) && count > 0;
        }
    }
}
