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
        // v4：记录天数模式 / 玩法风格，以及 ALL IN 的贷款、杠杆、道具效果、待生效投资道具。
        // v5：背包容量与实际占用、道具使用台账、ALL IN 长期效果（幸运壁垒 / 涨幅升级 / 每日标记）全部入档。
        public const int CurrentVersion = 6;

        public int version = CurrentVersion;
        public string savedAt = "";

        public int day = 1;

        /// <summary>天数模式：7 / 21 / 60 / 365 / 0（无限期）。</summary>
        public int modeDays = 7;

        /// <summary>玩法风格：0 普通、1 宝宝、2 ALL IN。</summary>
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

        /// <summary>背包容量上限（含“背包扩容”带来的加成）与实际占用格数。</summary>
        public int backpackCapacity = 64;
        public int usedCapacity;

        /// <summary>格式 "道具名|数量"。</summary>
        public List<string> backpack = new List<string>();

        /// <summary>
        /// A 侧快照（AStageSaveCoordinator.TryCaptureJson 的结果，JSON 字符串）。
        /// 时间 / 牌阵 / 市场事件 / 阅读器 全在里面；B 不再自己推算这些状态。
        /// </summary>
        public string aState = "";

        /// <summary>ALL IN 倒计时状态（AllInMode.CaptureState）。其他风格为空。</summary>
        public string allInState = "";

        /// <summary>贷款 / 杠杆账户（MarginAccount.CaptureState）。</summary>
        public string marginState = "";

        /// <summary>ALL IN 静态道具效果（AllModeEffects.CaptureState）。</summary>
        public string allModeState = "";

        /// <summary>已激活、等待翻牌生效的投资道具（InvestmentItemResolver.CaptureState）。</summary>
        public string investmentState = "";

        /// <summary>道具使用台账（小久状态面板里的历史列表）。</summary>
        public string itemLogState = "";
        // 道具每日及整局使用次数。
        public string itemLimitState = "";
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
