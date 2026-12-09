using UnityEngine;

namespace Kurumi.Core
{
    /// <summary>
    /// 通关解锁的天数模式。7 天是默认；通关 7 天解锁 21 天，依次往后，365 天通关解锁无限期。
    /// 解锁进度存 PlayerPrefs，跨存档、跨启动保留。
    /// </summary>
    public static class GameMode
    {
        public const int Infinite = 0;

        /// <summary>玩法风格：普通 / 宝宝（直给概率）/ ALL IN（随时在涨跌）。</summary>
        public enum Style
        {
            Normal = 0,
            Baby = 1,
            AllIn = 2,
        }

        private const string PlayedKey = "mode_played_once";
        private const string BabyStyleKey = "mode_style_baby";
        private const string StyleKey = "mode_style";
        private const string SelectedKey = "mode_selected_days";
        private const string UnlockPrefix = "mode_unlocked_days_";

        /// <summary>按解锁顺序排列，Infinite 放最后。</summary>
        public static readonly int[] Order = { 7, 21, 60, 365, Infinite };

        private static int selected = -1;

        public static int Selected
        {
            get
            {
                if (selected < 0) selected = Load();
                return selected;
            }
        }

        public static string Label(int days) => days == Infinite ? "无限期" : days + " 天";

        public static bool IsUnlocked(int days)
        {
            if (days == 7) return true;
            return PlayerPrefs.GetInt(UnlockPrefix + days, 0) == 1;
        }

        public static void Select(int days)
        {
            selected = IsUnlocked(days) ? days : 7;
            PlayerPrefs.SetInt(SelectedKey, selected);
            PlayerPrefs.Save();
        }

        /// <summary>切到下一个已解锁的模式；没有别的解锁项时停在当前。</summary>
        public static int CycleNext()
        {
            int start = IndexOf(Selected);
            for (int step = 1; step <= Order.Length; step++)
            {
                int candidate = Order[(start + step) % Order.Length];
                if (!IsUnlocked(candidate)) continue;
                Select(candidate);
                return Selected;
            }
            return Selected;
        }

        /// <summary>通关某一模式后调用：解锁它的下一档。</summary>
        /// <summary>通关某一模式后调用：解锁它的下一档，返回新解锁的天数（0 表示没有新解锁）。</summary>
        public static int MarkCleared(int days)
        {
            int index = IndexOf(days);
            if (index < 0 || index + 1 >= Order.Length) return 0;

            int next = Order[index + 1];
            if (IsUnlocked(next)) return 0;

            PlayerPrefs.SetInt(UnlockPrefix + next, 1);
            PlayerPrefs.Save();
            Debug.Log("[GameMode] 通关 " + Label(days) + "，解锁 " + Label(next));
            return next;
        }

        /// <summary>是否解锁了 7 天以外的模式（决定开始菜单要不要弹选择面板）。</summary>
        public static bool HasUnlockedBeyondDefault
        {
            get
            {
                for (int i = 1; i < Order.Length; i++)
                {
                    if (IsUnlocked(Order[i])) return true;
                }
                return false;
            }
        }

        /// <summary>调试用：清空所有解锁。</summary>
        public static void ResetUnlocks()
        {
            foreach (int days in Order)
            {
                PlayerPrefs.DeleteKey(UnlockPrefix + days);
            }
            PlayerPrefs.DeleteKey(SelectedKey);
            selected = -1;
            PlayerPrefs.Save();
        }


        /// <summary>玩家是否已经完整玩过至少一局（宝宝模式的解锁条件）。</summary>
        public static bool PlayedOnce => PlayerPrefs.GetInt(PlayedKey, 0) == 1;

        /// <summary>开局时调用，记下"玩过一次"。</summary>
        public static void MarkPlayed()
        {
            if (PlayerPrefs.GetInt(PlayedKey, 0) == 1) return;
            PlayerPrefs.SetInt(PlayedKey, 1);
            PlayerPrefs.Save();
        }

        /// <summary>宝宝模式：文案直接给出事件的涨跌影响与真假，状态面板也显示真实概率。</summary>
        /// <summary>点了「新游戏」后置位；游戏场景启动时消费一次，用来清掉不随场景重载的静态状态。</summary>
        public static bool PendingNewRun { get; set; }

        public static bool BabyUnlocked =>
            PlayedOnce || HasUnlockedBeyondDefault;

        public static bool IsBaby => CurrentStyle == Style.Baby;

        /// <summary>ALL IN：股票每 0.5 秒自己涨跌，结算不自动清仓。</summary>
        public static bool IsAllIn => CurrentStyle == Style.AllIn;

        /// <summary>是否直接把真实概率告诉玩家（宝宝模式与 ALL IN 都是）。</summary>
        public static bool ShowsTrueOdds => IsBaby || IsAllIn;

        public static Style CurrentStyle
        {
            get
            {
                // 新键没有时回退到旧的宝宝开关，老存档不至于丢设置
                if (PlayerPrefs.HasKey(StyleKey))
                    return (Style)PlayerPrefs.GetInt(StyleKey, 0);
                return PlayerPrefs.GetInt(BabyStyleKey, 0) == 1 ? Style.Baby : Style.Normal;
            }
        }

        public static void SetStyle(Style style)
        {
            PlayerPrefs.SetInt(StyleKey, (int)style);
            PlayerPrefs.SetInt(BabyStyleKey, style == Style.Baby ? 1 : 0);
            PlayerPrefs.Save();
        }

        public static void SetBaby(bool on) => SetStyle(on ? Style.Baby : Style.Normal);

        public static string StyleLabel
        {
            get
            {
                switch (CurrentStyle)
                {
                    case Style.Baby: return "宝宝模式";
                    case Style.AllIn: return "ALL IN";
                    default: return "普通模式";
                }
            }
        }

        public static int ToDueDay(int days) => days == Infinite ? int.MaxValue : days;

        /// <summary>I01：天数模式 + 玩法风格是否合法（读档/存档校验用）。</summary>
        public static bool IsValidMode(int days, Style style)
        {
            return System.Array.IndexOf(Order, days) >= 0 &&
                System.Enum.IsDefined(typeof(Style), style);
        }

        /// <summary>I01：某一天在该天数模式下是否合法。</summary>
        public static bool IsValidDay(int day, int days)
        {
            return day >= 1 && System.Array.IndexOf(Order, days) >= 0 && day <= ToDueDay(days);
        }

        /// <summary>
        /// I01：读档时直接恢复到存档里的模式。不做解锁检查——
        /// 存档本身就是"玩家已经拥有这个模式"的证据，否则长周期存档在换机器后会读不开。
        /// </summary>
        public static bool TryRestoreRunMode(int days, Style style)
        {
            if (!IsValidMode(days, style)) return false;

            selected = days;
            PlayerPrefs.SetInt(SelectedKey, days);
            PlayerPrefs.SetInt(StyleKey, (int)style);
            PlayerPrefs.SetInt(BabyStyleKey, style == Style.Baby ? 1 : 0);
            PlayerPrefs.SetInt(UnlockPrefix + days, 1);
            PlayerPrefs.Save();
            return true;
        }

        /// <summary>
        /// 各模式初始欠款。天数越长，总欠款越高，但摊到每一天反而更宽松，
        /// 让长档不再只是"同一笔债拖更久"。
        /// </summary>
        public static int DebtFor(int days)
        {
            switch (days)
            {
                case 21: return 6000;      // 约 286 / 天
                case 60: return 16000;     // 约 267 / 天
                case 365: return 52000;    // 约 142 / 天，长档靠复利和事件堆难度
                case Infinite: return 150000;
                default: return 1900;      // 7 天
            }
        }

        private static int Load()
        {
            int days = PlayerPrefs.GetInt(SelectedKey, 7);
            return IsUnlocked(days) ? days : 7;
        }

        private static int IndexOf(int days)
        {
            for (int i = 0; i < Order.Length; i++)
            {
                if (Order[i] == days) return i;
            }
            return -1;
        }
    }
}
