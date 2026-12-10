using System;
using System.Collections.Generic;
using UnityEngine;

public partial class MarketEventController
{
    public enum ReportRule
    {
        Unconfigured,
        FinalUpChanceComparedWithBase
    }

    [SerializeField] private ReportRule reportRule = ReportRule.Unconfigured;
    [Min(0)][SerializeField] private float neutralBand;

    public bool ReportRuleConfigured =>
        reportRule != ReportRule.Unconfigured;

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

        // 保存当前轮次的事件抽取标记。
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

        // 保存当前轮次的事件抽取标记。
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
                if (!item || item.eventId != id || !seen.Add(item))
                    continue;

                // 不同资源不能共用 Event Id。
                if (found) return null;

                found = item;
            }
        }

        return found;
    }

    // ================= 状态校验 =================

    // 兼容原有单参数调用。
    public bool ValidateState(State state)
    {
        return ValidateState(
            state,
            Kurumi.Core.GameMode.Selected);
    }

    // 兼容原有双参数调用。
    public bool ValidateState(State state, int modeDays)
    {
        return ValidateState(
            state,
            modeDays,
            Kurumi.Core.GameMode.CurrentStyle);
    }

    // 同时依据天数模式及玩法模式校验。
    public bool ValidateState(
        State state,
        int modeDays,
        Kurumi.Core.GameMode.Style style)
    {
        // 检查基础状态及每日事件额度。
        if (state == null ||
            !AStageModeRules.IsValidMode(modeDays, style) ||
            !AStageModeRules.IsValidDay(state.day, modeDays) ||
            state.created < 0 ||
            state.created > state.runSerial ||
            (style != Kurumi.Core.GameMode.Style.AllIn &&
            state.created > maxNewPerDay) ||
            state.inserted < 0 ||
            state.inserted > GetInsertCap(style) ||
            state.inserted > state.created ||
            state.runSerial < 0 ||
            state.live == null ||
            state.live.Count > state.runSerial ||
            (style != Kurumi.Core.GameMode.Style.AllIn &&
             state.live.Count > maxActive) ||
            state.triggeredEventIds == null)
            return false;

        // 检查事件触发历史。
        var history = new HashSet<string>();

        foreach (var eventId in state.triggeredEventIds)
        {
            if (string.IsNullOrEmpty(eventId) ||
                !history.Add(eventId))
                return false;

            var data = FindDefinition(eventId);

            if (!data) return false;

            // 普通及宝宝模式不能存在 ALL IN 专属事件。
            if (data.allModeOnly !=
    (style == Kurumi.Core.GameMode.Style.AllIn))
                return false;
        }

        // 7天模式禁止重复抽取。
        // 长周期模式允许事件循环。
        if (history.Count > state.runSerial)
            return false;

        if (modeDays == 7 &&
            style != Kurumi.Core.GameMode.Style.AllIn &&
            history.Count != state.runSerial)
            return false;

        var ids = new HashSet<int>();
        var events = new HashSet<string>();

        // 检查所有活动事件。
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

            // 检查活动事件是否符合玩法模式。
            if (data.allModeOnly !=
    (style == Kurumi.Core.GameMode.Style.AllIn))
                return false;

            var node = Array.Find(
                data.nodes,
                n => n != null && n.id == saved.nodeId);

            // 使用与实际运行一致的事件持续时间规则。
            if (node == null ||
                saved.left < 1 ||
                saved.left > NodeDuration(data, node, style))
                return false;
        }

        // 检查当前选中的事件是否合法。
        return state.selectedRunId == 0
            ? state.live.Count == 0
            : ids.Contains(state.selectedRunId);
    }

    // ================= 状态恢复 =================

    // 兼容原有单参数调用。
    public void RestoreState(State state)
    {
        RestoreState(
            state,
            Kurumi.Core.GameMode.Selected);
    }

    // 兼容原有双参数调用。
    public void RestoreState(State state, int modeDays)
    {
        RestoreState(
            state,
            modeDays,
            Kurumi.Core.GameMode.CurrentStyle);
    }

    // 根据指定天数及玩法模式恢复状态。
    public void RestoreState(
        State state,
        int modeDays,
        Kurumi.Core.GameMode.Style style)
    {
        if (!ValidateState(state, modeDays, style))
            throw new ArgumentException("事件存档无效。");

        // 清除读档前的活动事件与触发历史。
        live.Clear();
        triggeredEvents.Clear();

        // 恢复事件抽取标记。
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
                    n => n != null && n.id == saved.nodeId),
                left = saved.left,
                runId = saved.runId
            };

            live.Add(item);

            if (item.runId == state.selectedRunId)
                selectedEvent = item;
        }

        // 直接恢复状态，不重新触发事件或发布文章。
    }

    public void RefreshAfterRestore()
    {
        RefreshBulletin();
    }
}