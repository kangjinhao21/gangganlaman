using System;
using System.Collections.Generic;

namespace Kurumi.Save
{
    /// <summary>
    /// 存档内容。JsonUtility 不支持 decimal，所以金额统一用 float 存取，读回来再转 decimal。
    /// </summary>
    [Serializable]
    public class GameSaveData
    {
        public int version = 1;
        public string savedAt = "";

        public int day = 1;
        public int timeRemaining = 10;
        public int timeMax = 10;
        public int workCount = 2;
        public bool settled;

        public float money = 1000f;
        public float debt = 2000f;
        public int debtDay = 1;

        public float stockPrice = 100f;
        public int stockShares;
        public float stockInitial = 100f;

        /// <summary>格式 "道具名|数量"。</summary>
        public List<string> backpack = new List<string>();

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
