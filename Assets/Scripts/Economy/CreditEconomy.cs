using UnityEngine;

namespace Kurumi.Economy
{
    /// <summary>
    /// ALL IN 长周期（>7 天）模式专用的信用点货币与阶段资产校验。
    /// 只在 ALL 模式且天数 > 7 时启用。
    /// </summary>
    public static class CreditEconomy
    {
        /// <summary>当前持有信用点。</summary>
        public static int Credits { get; private set; }

        /// <summary>已完成的校验次数（0 表示还没校验过）。</summary>
        public static int StageIndex { get; private set; }

        /// <summary>是否启用信用点体系。</summary>
        public static bool Enabled =>
            Kurumi.Core.GameMode.IsAllIn &&
            Kurumi.Core.GameMode.Selected > 7;

        // ===== 可被道具修改的参数 =====
        /// <summary>成功校验的基础奖励。</summary>
        public static int RewardBase = 5;
        /// <summary>利息上限。</summary>
        public static int InterestCap = 10;

        // ===== 校验值与增长率 =====
        public static int FirstTarget = 2000;
        public static float FirstGrowth = 1.5f;
        public static float GrowthStep = 0.2f;

        /// <summary>第 index 次校验（1 起）的目标资产。</summary>
        public static int TargetForStage(int index)
        {
            if (index <= 1) return FirstTarget;

            float v = FirstTarget;
            float growth = FirstGrowth;
            for (int i = 2; i <= index; i++)
            {
                v *= growth;
                growth += GrowthStep;
            }
            return Mathf.RoundToInt(v);
        }

        /// <summary>下一次校验的目标值。</summary>
        public static int NextTarget => TargetForStage(StageIndex + 1);

        /// <summary>下一次校验的基准截止日（不含道具延长）。提前达标后会从当天重新起算。</summary>
        private static int deadlineBaseDay = 7;

        /// <summary>下一次校验的截止日（第几天），含道具延长。</summary>
        public static int NextDeadlineDay => deadlineBaseDay + DeadlineExtension;

        /// <summary>道具给出的截止日延长天数，校验通过后清零。</summary>
        public static int DeadlineExtension { get; private set; }

        /// <summary>延长当前阶段的校验截止日。</summary>
        public static void ExtendDeadline(int days)
        {
            if (days > 0) DeadlineExtension += days;
        }

        public static void ResetForNewGame()
        {
            Credits = 0;
            StageIndex = 0;
            DeadlineExtension = 0;
            deadlineBaseDay = 7;
        }

        public static void SetCredits(int value) => Credits = Mathf.Max(0, value);

        public static void Add(int amount)
        {
            if (amount <= 0) return;
            Credits += amount;
        }

        public static bool TrySpend(int amount)
        {
            if (amount <= 0) return true;
            if (Credits < amount) return false;
            Credits -= amount;
            return true;
        }

        /// <summary>校验结果：是否达标、各项奖励。</summary>
        public struct CheckResult
        {
            public bool passed;
            public int target;
            public decimal asset;
            public int baseReward;
            public int earlyBonus;
            public int interest;
            public int total;

            public string Describe() =>
                (passed ? "校验通过" : "校验失败") +
                "\n目标资产：" + target.ToString("N0") +
                "\n当前总资产：" + asset.ToString("N0") +
                (passed
                    ? "\n基础奖励：+" + baseReward +
                      "\n提前奖励：+" + earlyBonus +
                      "\n信用点利息：+" + interest +
                      "\n合计：+" + total
                    : string.Empty);
        }

        /// <summary>用当前资产做一次校验，通过则发放奖励并推进阶段。</summary>
        public static CheckResult RunCheck(decimal asset, int currentDay)
        {
            var result = new CheckResult
            {
                target = NextTarget,
                asset = asset,
                passed = asset >= NextTarget
            };

            if (!result.passed) return result;

            int earlyDays = Mathf.Max(0, NextDeadlineDay - currentDay);
            int interest = Mathf.Clamp(Credits / 10, 0, InterestCap);

            result.baseReward = RewardBase;
            result.earlyBonus = earlyDays;
            result.interest = interest;
            result.total = result.baseReward + result.earlyBonus + result.interest;

            Credits += result.total;
            StageIndex++;
            DeadlineExtension = 0;
            // 提前或按时达标：下一次校验从「今天」重新起算 7 天
            deadlineBaseDay = currentDay + 7;
            return result;
        }
    }
}
