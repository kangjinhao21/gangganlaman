using System;
using UnityEngine;

namespace Kurumi.Economy
{
    /// <summary>ALL IN 长周期信用点及阶段资产校验。</summary>
    public static class CreditEconomy
    {
        public static int Credits { get; private set; }
        public static int StageIndex { get; private set; }

        public static bool Enabled =>
            Kurumi.Core.GameMode.IsAllIn &&
            Kurumi.Core.GameMode.Selected > 7;

        // 基础经济配置。
        public static int RewardBase = 5;
        public static int InterestCap = 10;
        public static int FirstTarget = 2000;
        public static float FirstGrowth = 1.5f;
        public static float GrowthStep = 0.2f;

        // 剩余双倍利息校验次数。
        public static int DoubleInterestChecksRemaining
        {
            get;
            private set;
        }

        // 当前实际生效的利息上限。
        public static int EffectiveInterestCap =>
            DoubleInterestChecksRemaining > 0
                ? (int)Math.Min(
                    (long)InterestCap * 2,
                    int.MaxValue)
                : InterestCap;

        // 当前信用点能够产生的利息。
        public static int CurrentInterest =>
            Mathf.Clamp(
                Credits / 10,
                0,
                EffectiveInterestCap);

        // ================= 阶段目标 =================

        public static long TargetForStage(int index)
        {
            if (index <= 1)
                return FirstTarget;

            double v = FirstTarget;
            double growth = FirstGrowth;

            for (int i = 2; i <= index; i++)
            {
                v *= growth;
                growth += GrowthStep;
                if (v >= 9e15) { v = 9e15; break; }
            }

            return (long)System.Math.Round(v);
        }

        public static long NextTarget =>
            TargetForStage(StageIndex + 1);

        private static int deadlineBaseDay = 7;

        public static int NextDeadlineDay =>
            deadlineBaseDay + DeadlineExtension;

        public static int DeadlineExtension
        {
            get;
            private set;
        }

        public static void ExtendDeadline(int days)
        {
            if (days > 0)
                DeadlineExtension += days;
        }

        // ================= 新局重置 =================

        public static void ResetForNewGame()
        {
            Credits = 0;
            StageIndex = 0;
            DeadlineExtension = 0;
            deadlineBaseDay = 7;

            RewardBase = 5;
            InterestCap = 10;

            DoubleInterestChecksRemaining = 0;

            FirstTarget = 2000;
            FirstGrowth = 1.5f;
            GrowthStep = 0.2f;
        }

        // ================= 存档结构 =================

        [Serializable]
        public class State
        {
            public int version;
            public int credits;
            public int stageIndex;
            public int deadlineBaseDay;
            public int deadlineExtension;
            public int rewardBase;
            public int interestCap;
            public int doubleInterestChecksRemaining;
            public int firstTarget;
            public float firstGrowth;
            public float growthStep;
        }

        // 采集信用点及道具效果快照。
        public static string CaptureState() =>
            JsonUtility.ToJson(new State
            {
                version = 1,
                credits = Credits,
                stageIndex = StageIndex,
                deadlineBaseDay = deadlineBaseDay,
                deadlineExtension = DeadlineExtension,
                rewardBase = RewardBase,
                interestCap = InterestCap,

                doubleInterestChecksRemaining =
                    DoubleInterestChecksRemaining,

                firstTarget = FirstTarget,
                firstGrowth = FirstGrowth,
                growthStep = GrowthStep
            });

        private static bool IsFinite(float v)
        {
            return !float.IsNaN(v) &&
                   !float.IsInfinity(v);
        }

        // 读取并校验信用点存档。
        private static bool TryReadState(
            string json,
            out State state)
        {
            state = null;

            if (string.IsNullOrWhiteSpace(json))
                return false;

            try
            {
                state = JsonUtility.FromJson<State>(json);

                return state != null &&
                    state.version == 1 &&
                    state.credits >= 0 &&
                    state.stageIndex >= 0 &&
                    state.stageIndex < int.MaxValue &&
                    state.deadlineBaseDay >= 7 &&
                    state.deadlineExtension >= 0 &&
                    (long)state.deadlineBaseDay +
                        state.deadlineExtension <= int.MaxValue &&
                    state.rewardBase >= 0 &&
                    state.interestCap >= 0 &&
                    state.doubleInterestChecksRemaining >= 0 &&
                    state.doubleInterestChecksRemaining <= 2 &&
                    state.firstTarget > 0 &&
                    IsFinite(state.firstGrowth) &&
                    state.firstGrowth > 0f &&
                    IsFinite(state.growthStep) &&
                    state.growthStep >= 0f;
            }
            catch
            {
                return false;
            }
        }

        public static bool ValidateState(string json)
        {
            return TryReadState(json, out _);
        }

        // 恢复信用点及道具效果。
        public static bool TryRestoreState(string json)
        {
            if (!TryReadState(json, out State s))
                return false;

            Credits = s.credits;
            StageIndex = s.stageIndex;
            deadlineBaseDay = s.deadlineBaseDay;
            DeadlineExtension = s.deadlineExtension;
            RewardBase = s.rewardBase;
            InterestCap = s.interestCap;

            DoubleInterestChecksRemaining =
                s.doubleInterestChecksRemaining;

            FirstTarget = s.firstTarget;
            FirstGrowth = s.firstGrowth;
            GrowthStep = s.growthStep;

            return true;
        }

        // ================= 信用点操作 =================

        public static void SetCredits(int value)
        {
            Credits = Mathf.Max(0, value);
        }

        public static void Add(int amount)
        {
            if (amount <= 0)
                return;

            Credits += amount;
        }

        public static bool TrySpend(int amount)
        {
            if (amount <= 0)
                return true;

            if (Credits < amount)
                return false;

            Credits -= amount;
            return true;
        }

        // ================= 经济类道具 =================

        public static bool IsCreditItem(ItemEffect effect)
        {
            return effect == ItemEffect.AllCreditInterestCap ||
                effect == ItemEffect.AllCreditCashInterest ||
                effect == ItemEffect.AllCreditRewardBonus ||
                effect == ItemEffect.AllCreditDoubleInterest;
        }

        public static bool TryApplyCreditItem(ItemEffect effect)
        {
            if (!Enabled)
                return false;

            switch (effect)
            {
                // 利率特许：永久提高利息上限。
                case ItemEffect.AllCreditInterestCap:
                    {
                        if (InterestCap == int.MaxValue)
                            return false;

                        InterestCap++;
                        return true;
                    }

                // 提前兑息：立即获得当前利息的四倍。
                case ItemEffect.AllCreditCashInterest:
                    {
                        long reward = (long)CurrentInterest * 4;

                        if (reward <= 0 ||
                            reward > int.MaxValue - (long)Credits)
                            return false;

                        Add((int)reward);
                        return true;
                    }

                // 信用评级：永久提高校验基础奖励。
                case ItemEffect.AllCreditRewardBonus:
                    {
                        if (RewardBase == int.MaxValue)
                            return false;

                        RewardBase++;
                        return true;
                    }

                // 双倍利息协议：接下来两次校验上限翻倍。
                case ItemEffect.AllCreditDoubleInterest:
                    {
                        if (DoubleInterestChecksRemaining > 0)
                            return false;

                        DoubleInterestChecksRemaining = 2;
                        return true;
                    }

                default:
                    return false;
            }
        }

        // ================= 阶段校验结果 =================

        public struct CheckResult
        {
            public bool passed;
            public long target;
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

        // ================= 阶段校验结算 =================

        public static CheckResult RunCheck(
            decimal asset,
            int currentDay)
        {
            var result = new CheckResult
            {
                target = NextTarget,
                asset = asset,
                passed = asset >= NextTarget
            };

            // 校验失败不发放奖励，不消耗道具次数。
            if (!result.passed)
                return result;

            int earlyDays = Mathf.Max(
                0,
                NextDeadlineDay - currentDay);

            int interest = CurrentInterest;

            result.baseReward = RewardBase;
            result.earlyBonus = earlyDays;
            result.interest = interest;

            result.total =
                result.baseReward +
                result.earlyBonus +
                result.interest;

            Credits += result.total;
            StageIndex++;

            // 成功校验后消耗一次双倍利息机会。
            if (DoubleInterestChecksRemaining > 0)
                DoubleInterestChecksRemaining--;

            DeadlineExtension = 0;
            deadlineBaseDay = currentDay + 7;

            return result;
        }
    }
}