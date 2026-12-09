using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kurumi.Core
{
    /// <summary>道具每日及整局使用次数。换日清当日，开局清全部，存读档恢复两者。</summary>
    public static class ItemDailyLimit
    {
        private static readonly Dictionary<string, int> usedToday = new Dictionary<string, int>();
        private static readonly Dictionary<string, int> usedTotal = new Dictionary<string, int>();
        private static TimeController boundClock;

        [Serializable]
        public class Entry
        {
            public string itemName;
            public int today;
            public int total;
        }

        [Serializable]
        public class State
        {
            public List<Entry> entries;
        }

        public static int UsedToday(string itemName) =>
            itemName != null && usedToday.TryGetValue(itemName, out var n) ? n : 0;

        public static int UsedTotal(string itemName) =>
            itemName != null && usedTotal.TryGetValue(itemName, out var n) ? n : 0;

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
            int today = UsedToday(itemName);
            int total = UsedTotal(itemName);
            usedToday[itemName] = today < int.MaxValue ? today + 1 : today;
            usedTotal[itemName] = total < int.MaxValue ? total + 1 : total;
        }

        public static void ResetToday() => usedToday.Clear();

        public static void ResetAll()
        {
            if (boundClock != null) boundClock.DayStarted -= ResetToday;
            boundClock = null;
            usedToday.Clear();
            usedTotal.Clear();
        }

        private static void EnsureSubscribed()
        {
            var clock = TimeController.Instance;
            if (clock == null)
                clock = UnityEngine.Object.FindAnyObjectByType<TimeController>(FindObjectsInactive.Include);
            if (clock == null || clock == boundClock) return;
            if (boundClock != null) boundClock.DayStarted -= ResetToday;
            boundClock = clock;
            boundClock.DayStarted += ResetToday;
            // 重新绑定不能清空已经恢复的使用次数。
        }

        public static string CaptureState()
        {
            var state = new State { entries = new List<Entry>() };
            var names = new List<string>(usedTotal.Keys);
            names.Sort(StringComparer.Ordinal);
            foreach (string name in names)
            {
                state.entries.Add(new Entry
                {
                    itemName = name,
                    today = UsedToday(name),
                    total = UsedTotal(name)
                });
            }
            return JsonUtility.ToJson(state);
        }

        private static bool TryReadState(string json, out State state)
        {
            state = null;
            if (string.IsNullOrWhiteSpace(json)) return false;
            try
            {
                state = JsonUtility.FromJson<State>(json);
                if (state == null || state.entries == null) return false;
                var names = new HashSet<string>(StringComparer.Ordinal);
                foreach (var entry in state.entries)
                {
                    if (entry == null || string.IsNullOrWhiteSpace(entry.itemName) ||
                        !names.Add(entry.itemName) || entry.today < 0 ||
                        entry.total <= 0 || entry.today > entry.total)
                        return false;
                }
                return true;
            }
            catch { return false; }
        }

        public static bool ValidateState(string json) => TryReadState(json, out _);

        public static bool TryRestoreState(string json)
        {
            if (!TryReadState(json, out State state)) return false;
            EnsureSubscribed();
            usedToday.Clear();
            usedTotal.Clear();
            foreach (var entry in state.entries)
            {
                if (entry.today > 0) usedToday.Add(entry.itemName, entry.today);
                usedTotal.Add(entry.itemName, entry.total);
            }
            return true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ApplyReset() => ResetAll();
    }
}
