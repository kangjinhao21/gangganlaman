using System;
using System.Collections.Generic;

namespace Kurumi.Save
{
    /// <summary>存档数据。金额沿用原有 float 序列化格式。</summary>
    [Serializable]
    public class GameSaveData
    {
        // v8：新增背包临时效果快照；保留 v7 的信用点和道具次数。旧版本不自动迁移。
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

        public float money = 1000f;
        public float debt = 1900f;
        public int debtDay = 1;
        public float stockPrice = 100f;
        public int stockShares;
        public float stockInitial = 100f;
        public int backpackCapacity = 64;
        public int usedCapacity;
        // 每条为“道具名|数量”。
        public List<string> backpack = new List<string>();

        public string aState = "";
        // 保留旧字段；实际倒计时恢复由 A 快照统一执行。
        public string allInState = "";
        public string marginState = "";
        public string allModeState = "";
        public string investmentState = "";
        public string itemLogState = "";
        public string itemLimitState = "";
        public string creditState = "";
        public string backpackEffectState = "";
        // v9：牌盘标记（index:kind,kind;...）
        public string cardMarksState = "";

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
