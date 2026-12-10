using System;
using UnityEngine;

namespace Kurumi.Economy
{
    /// <summary>ALL IN 长周期（大于7天）信用点及阶段资产校验。</summary>
    public static class CreditEconomy
    {
        public static int Credits { get; private set; }
        public static int StageIndex { get; private set; }
        public static bool Enabled => Kurumi.Core.GameMode.IsAllIn && Kurumi.Core.GameMode.Selected > 7;

        // 保留 B 侧现有数值配置与公开接口。
        public static int RewardBase = 5;
        public static int InterestCap = 10;
        public static int FirstTarget = 2000;
        public static float FirstGrowth = 1.5f;
        public static float GrowthStep = 0.2f;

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

        public static int NextTarget => TargetForStage(StageIndex + 1);
        private static int deadlineBaseDay = 7;
        public static int NextDeadlineDay => deadlineBaseDay + DeadlineExtension;
        public static int DeadlineExtension { get; private set; }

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
            RewardBase = 5;
            InterestCap = 10;
            FirstTarget = 2000;
            FirstGrowth = 1.5f;
            GrowthStep = 0.2f;
        }

        // v7 信用点快照。保存基准截止日，不将延长天数重复计入。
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
            public int firstTarget;
            public float firstGrowth;
            public float growthStep;
        }

        public static string CaptureState() => JsonUtility.ToJson(new State
        {
            version = 1,
            credits = Credits,
            stageIndex = StageIndex,
            deadlineBaseDay = deadlineBaseDay,
            deadlineExtension = DeadlineExtension,
            rewardBase = RewardBase,
            interestCap = InterestCap,
            firstTarget = FirstTarget,
            firstGrowth = FirstGrowth,
            growthStep = GrowthStep
        });

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        private static bool TryReadState(string json, out State state)
        {
            state = null;
            if (string.IsNullOrWhiteSpace(json)) return false;
            try
            {
                state = JsonUtility.FromJson<State>(json);
                return state != null && state.version == 1 &&
                    state.credits >= 0 && state.stageIndex >= 0 && state.stageIndex < int.MaxValue &&
                    state.deadlineBaseDay >= 7 && state.deadlineExtension >= 0 &&
                    (long)state.deadlineBaseDay + state.deadlineExtension <= int.MaxValue &&
                    state.rewardBase >= 0 && state.interestCap >= 0 && state.firstTarget > 0 &&
                    IsFinite(state.firstGrowth) && state.firstGrowth > 0f &&
                    IsFinite(state.growthStep) && state.growthStep >= 0f;
            }
            catch { return false; }
        }

        public static bool ValidateState(string json) => TryReadState(json, out _);

        public static bool TryRestoreState(string json)
        {
            if (!TryReadState(json, out State s)) return false;
            Credits = s.credits;
            StageIndex = s.stageIndex;
            deadlineBaseDay = s.deadlineBaseDay;
            DeadlineExtension = s.deadlineExtension;
            RewardBase = s.rewardBase;
            InterestCap = s.interestCap;
            FirstTarget = s.firstTarget;
            FirstGrowth = s.firstGrowth;
            GrowthStep = s.growthStep;
            return true;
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

        // 保留 B 侧原有校验和奖励公式，数值平衡另行确认。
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
            deadlineBaseDay = currentDay + 7;
            return result;
        }
    }
}
