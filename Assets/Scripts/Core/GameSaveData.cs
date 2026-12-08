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
        /// <summary>
        /// 当前能读写的存档版本。改规则（天数/时间格/字段含义）时必须 +1，并在 SaveSystem 里写迁移。
        /// v2：加入 A 侧快照（时间 / 牌阵 / 市场事件 / 阅读器），与 B 数据写在同一个槽位。
        /// </summary>
        // v3：每日12格行动时间、新版事件数据及推进规则。
        public const int CurrentVersion = 3;

        public int version = CurrentVersion;
        public string savedAt = "";

        public int day = 1;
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

        /// <summary>格式 "道具名|数量"。</summary>
        public List<string> backpack = new List<string>();

        /// <summary>
        /// A 侧快照（AStageSaveCoordinator.TryCaptureJson 的结果，JSON 字符串）。
        /// 时间 / 牌阵 / 市场事件 / 阅读器 全在里面；B 不再自己推算这些状态。
        /// </summary>
        public string aState = "";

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
