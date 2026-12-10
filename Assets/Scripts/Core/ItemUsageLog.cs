using System;
using System.Collections.Generic;
using UnityEngine;
using Kurumi.Save;

namespace Kurumi.Core
{
    public class ItemLogEntry
    {
        public string itemName;
        public string summary;
        public string detail;
        public decimal money;
        public int day;
        public bool pending;
    }

    /// <summary>道具使用台账，保留最近30条记录。</summary>
    public static class ItemUsageLog
    {
        private const int MaxEntries = 30;
        public static readonly List<ItemLogEntry> Entries = new List<ItemLogEntry>();
        public static event Action Changed;

        public static void Add(string itemName, string summary, string detail,
            decimal money = 0m, bool pending = false, int day = 0)
        {
            var entry = new ItemLogEntry
            {
                itemName = itemName ?? "?",
                summary = summary ?? "",
                detail = detail ?? "",
                money = money,
                pending = pending,
                day = day,
            };
            Entries.Insert(0, entry);
            if (Entries.Count > MaxEntries) Entries.RemoveRange(MaxEntries, Entries.Count - MaxEntries);
            Changed?.Invoke();
            string toast = pending
                ? "「" + entry.itemName + "」已使用，下次翻牌生效"
                : "「" + entry.itemName + "」已生效";
            if (entry.money != 0m)
                toast += "　¥" + entry.money.ToString("0.00");
            SettlementToast.Notify(toast, !pending);
        }

        public static void Clear()
        {
            Entries.Clear();
            Changed?.Invoke();
        }

        [Serializable]
        public class EntryState
        {
            public string itemName;
            public string summary;
            public string detail;
            public float money;
            public int moneyFormat;
            public string moneyExact = "";
            public int day;
            public bool pending;
        }

        [Serializable]
        public class LogState
        {
            public List<EntryState> entries = new List<EntryState>();
        }

        public static string CaptureState()
        {
            var state = new LogState();
            for (int i = 0; i < Entries.Count; i++)
            {
                var e = Entries[i];
                if (e == null) continue;
                state.entries.Add(new EntryState
                {
                    itemName = e.itemName,
                    summary = e.summary,
                    detail = e.detail,
                    money = (float)e.money,
                    moneyFormat = 1,
                    moneyExact = MoneySaveCodec.Encode(e.money),
                    day = e.day,
                    pending = e.pending,
                });
            }
            return JsonUtility.ToJson(state);
        }

        public static void RestoreState(string json)
        {
            // 先完整解析，再替换台账。失败抛出异常，让存档事务回滚。
            var restored = new List<ItemLogEntry>();
            if (!string.IsNullOrEmpty(json))
            {
                var state = JsonUtility.FromJson<LogState>(json);
                if (state == null || state.entries == null || state.entries.Count > MaxEntries)
                    throw new ArgumentException("道具使用台账非法");
                foreach (var e in state.entries)
                {
                    if (e == null || string.IsNullOrEmpty(e.itemName) || e.day < 0 ||
                        !MoneySaveCodec.TryRead(e.moneyExact, e.money, e.moneyFormat, out decimal money))
                        throw new ArgumentException("道具使用台账金额或条目非法");
                    restored.Add(new ItemLogEntry
                    {
                        itemName = e.itemName,
                        summary = e.summary ?? "",
                        detail = e.detail ?? "",
                        money = money,
                        day = e.day,
                        pending = e.pending,
                    });
                }
            }
            Entries.Clear();
            Entries.AddRange(restored);
            Changed?.Invoke();
        }
    }
}
