using System.Collections.Generic;
using UnityEngine;

namespace Kurumi.Core
{
    /// <summary>
    /// 道具的「每天/每局使用上限」记账。
    /// 由背包在真正使用道具时调用 CanUse + MarkUsed，跨天自动清零。
    /// </summary>
    public static class ItemDailyLimit
    {
        private static readonly Dictionary<string, int> usedToday = new Dictionary<string, int>();
        private static readonly Dictionary<string, int> usedTotal = new Dictionary<string, int>();
        private static bool subscribed;

        public static int UsedToday(string itemName) =>
            itemName != null && usedToday.TryGetValue(itemName, out var v) ? v : 0;

        public static int UsedTotal(string itemName) =>
            itemName != null && usedTotal.TryGetValue(itemName, out var v) ? v : 0;

        /// <summary>还能不能用。limit 传 0 表示不限制；perRun 为 true 时按整局计数，否则按当天。</summary>
        public static bool CanUse(string itemName, int limit, bool perRun = false, int perRunLimit = 0)
        {
            EnsureSubscribed();
            if (string.IsNullOrEmpty(itemName)) return true;
            if (limit > 0 && UsedToday(itemName) >= limit) return false;
            if (perRun && perRunLimit > 0 && UsedTotal(itemName) >= perRunLimit) return false;
            return true;
        }

        public static void MarkUsed(string itemName)
        {
            if (string.IsNullOrEmpty(itemName)) return;
            EnsureSubscribed();
            usedToday[itemName] = UsedToday(itemName) + 1;
            usedTotal[itemName] = UsedTotal(itemName) + 1;
        }

        public static void ResetToday()
        {
            usedToday.Clear();
        }

        public static void ResetAll()
        {
            usedToday.Clear();
            usedTotal.Clear();
        }

        private static void EnsureSubscribed()
        {
            if (subscribed) return;
            subscribed = true;
            usedToday.Clear();
            usedTotal.Clear();
            var clock = Object.FindAnyObjectByType<TimeController>(FindObjectsInactive.Include);
            if (clock != null) clock.DayStarted += ResetToday;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ApplyReset()
        {
            subscribed = false;
            usedToday.Clear();
            usedTotal.Clear();
        }
    }
}
