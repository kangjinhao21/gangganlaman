using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kurumi.Core
{
    /// <summary>一条道具使用记录。供“小久的状态”面板展示历史。</summary>
    public class ItemLogEntry
    {
        public string itemName;
        public string summary;     // 一行摘要，列表里显示
        public string detail;      // 点开后显示的详细说明
        public decimal money;      // 涉及金额（保险赔付等），0 表示不涉及
        public int day;
        public bool pending;       // 已使用、等待生效（比如投资保险还没翻牌）
    }

    /// <summary>
    /// 道具使用台账：谁在什么时候用了什么、生效了什么、赔了多少钱。
    /// 只存内存，不写存档；重开一局清空。
    /// </summary>
    public static class ItemUsageLog
    {
        private const int MaxEntries = 30;

        public static readonly List<ItemLogEntry> Entries = new List<ItemLogEntry>();

        public static event Action Changed;

        public static void Add(string itemName, string summary, string detail, decimal money = 0m, bool pending = false, int day = 0)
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

            // 即时反馈：道具一用就弹提示条（和每日结算同一根样式）。
            string toast = pending
                ? "「" + entry.itemName + "」已使用，下次翻牌生效"
                : "「" + entry.itemName + "」已生效";
            if (entry.money != 0m)
            {
                toast += "　¥" + entry.money.ToString("0.00");
            }

            SettlementToast.Notify(toast, !pending);
        }

        public static void Clear()
        {
            Entries.Clear();
            Changed?.Invoke();
        }

        // ================= 存档 =================

        [Serializable]
        public class EntryState
        {
            public string itemName;
            public string summary;
            public string detail;
            public float money;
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
                    day = e.day,
                    pending = e.pending,
                });
            }
            return JsonUtility.ToJson(state);
        }

        public static void RestoreState(string json)
        {
            Entries.Clear();

            if (!string.IsNullOrEmpty(json))
            {
                try
                {
                    var state = JsonUtility.FromJson<LogState>(json);
                    if (state != null && state.entries != null)
                    {
                        for (int i = 0; i < state.entries.Count && i < MaxEntries; i++)
                        {
                            var e = state.entries[i];
                            if (e == null) continue;
                            Entries.Add(new ItemLogEntry
                            {
                                itemName = string.IsNullOrEmpty(e.itemName) ? "?" : e.itemName,
                                summary = e.summary ?? "",
                                detail = e.detail ?? "",
                                money = (decimal)e.money,
                                day = e.day,
                                pending = e.pending,
                            });
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[ItemLog] 台账恢复失败：" + ex.Message);
                    Entries.Clear();
                }
            }

            Changed?.Invoke();
        }
    }
}
