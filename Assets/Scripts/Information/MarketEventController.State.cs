using System;
using System.Collections.Generic;
using UnityEngine;

public partial class MarketEventController
{
    public enum ReportRule { Unconfigured, FinalUpChanceComparedWithBase }
    [SerializeField] private ReportRule reportRule = ReportRule.Unconfigured;
    [Min(0)] [SerializeField] private float neutralBand;
    public bool ReportRuleConfigured => reportRule != ReportRule.Unconfigured;
    public string GetMarketReport()
    {
        // 仅统计尚未到期的真实事件。
        float chance = baseUpChance;

        foreach (var item in live)
        {
            if (item.left <= 0) continue;
            if (!item.data.isTrueEvent) continue;

            chance += item.node.upChancePoints;
        }

        float difference = Mathf.Clamp(chance, 20, 80)
            - Mathf.Clamp(baseUpChance, 20, 80);

        return Mathf.Abs(difference) <= neutralBand
            ? "中性"
            : difference > 0 ? "利好" : "利空";
    }
    [Serializable]
    public class LiveState
    {
        public string eventId;
        public int nodeId, left, runId;
    }
    [Serializable]
    public class State
    {
        public int day, created, inserted, runSerial, selectedRunId;

        public List<LiveState> live = new List<LiveState>();

        // 保存本局已经触发过的全部事件。
        public List<string> triggeredEventIds = new List<string>();
    }
    public State CaptureState()
    {
        var state = new State
        {
            day = day,
            created = created,
            inserted = inserted,
            runSerial = runSerial,
            selectedRunId = selectedEvent == null
                ? 0
                : selectedEvent.runId
        };

        foreach (var item in live)
        {
            state.live.Add(new LiveState
            {
                eventId = item.data.eventId,
                nodeId = item.node.id,
                left = item.left,
                runId = item.runId
            });
        }

        // 保存整局事件触发历史。
        state.triggeredEventIds.AddRange(triggeredEvents);

        return state;
    }
    private MarketEventDefinition FindDefinition(string id)
    {
        MarketEventDefinition found = null;
        var seen = new HashSet<MarketEventDefinition>();
        foreach (var pool in new[] { morningPool, insertPool })
        {
            if (pool == null) continue;
            foreach (var item in pool)
            {
                if (!item || item.eventId != id || !seen.Add(item)) continue;
                if (found) return null; // 不同资源不能共用 Event Id。
                found = item;
            }
        }
        return found;
    }
    public bool ValidateState(State state)
    {
        // 检查基础状态与每日事件额度。
        if (state == null ||
            state.day < 1 || state.day > 7 ||
            state.created < 0 || state.created > maxNewPerDay ||
            state.inserted < 0 || state.inserted > maxInserts ||
            state.inserted > state.created ||
            state.runSerial < 0 ||
            state.live == null ||
            state.live.Count > maxActive ||
            state.triggeredEventIds == null)
            return false;

        // 检查整局事件触发历史。
        var history = new HashSet<string>();

        foreach (var eventId in state.triggeredEventIds)
        {
            if (string.IsNullOrEmpty(eventId) ||
                !history.Add(eventId) ||
                !FindDefinition(eventId))
                return false;
        }

        // 每次独立抽取事件只增加一次运行编号。
        if (history.Count != state.runSerial)
            return false;

        var ids = new HashSet<int>();
        var events = new HashSet<string>();

        foreach (var saved in state.live)
        {
            if (saved == null ||
                saved.runId <= 0 ||
                saved.runId > state.runSerial ||
                !ids.Add(saved.runId) ||
                !events.Add(saved.eventId) ||
                !history.Contains(saved.eventId))
                return false;

            var data = FindDefinition(saved.eventId);

            if (!data || data.nodes == null)
                return false;

            var node = Array.Find(
                data.nodes,
                n => n != null && n.id == saved.nodeId
            );

            // 剩余格数不能为负，也不能超过节点初始时长。
            if (node == null ||
                saved.left < 0 ||
                saved.left > Mathf.Max(1, node.duration))
                return false;

            // 剩余0格代表等待后续节点。
            if (saved.left == 0)
            {
                bool hasNext = Array.Exists(
                    data.nodes,
                    n => n != null && n.parentId == node.id
                );

                if (!hasNext)
                    return false;
            }
        }

        return state.selectedRunId == 0
            ? state.live.Count == 0
            : ids.Contains(state.selectedRunId);
    }
    public void RestoreState(State state)
    {
        if (!ValidateState(state))
            throw new ArgumentException("事件存档无效。");

        // 清除读档前的活动事件与触发历史。
        live.Clear();
        triggeredEvents.Clear();

        // 恢复整局已经触发过的事件。
        foreach (var eventId in state.triggeredEventIds)
        {
            triggeredEvents.Add(eventId);
        }

        // 恢复日期、每日额度和运行编号。
        day = state.day;
        created = state.created;
        inserted = state.inserted;
        runSerial = state.runSerial;

        selectedEvent = null;

        // 恢复活动事件及当前节点。
        foreach (var saved in state.live)
        {
            var data = FindDefinition(saved.eventId);

            var item = new Live
            {
                data = data,
                node = Array.Find(
                    data.nodes,
                    n => n != null && n.id == saved.nodeId
                ),
                left = saved.left,
                runId = saved.runId
            };

            live.Add(item);

            if (item.runId == state.selectedRunId)
                selectedEvent = item;
        }

        // 直接恢复状态，不重新触发事件或发布文章。
    }
    public void RefreshAfterRestore() { RefreshBulletin(); }
}
