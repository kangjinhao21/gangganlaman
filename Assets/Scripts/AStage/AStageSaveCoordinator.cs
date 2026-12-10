using System;
using UnityEngine;
using Kurumi.Core;
using Kurumi.UI;

// 负责 A 模块状态快照、校验、恢复及异常回滚。
public sealed class AStageSaveCoordinator : MonoBehaviour
{
    [SerializeField] private TimeController clock;
    [SerializeField] private CardBoardController board;
    [SerializeField] private CardTestUI cardUI;
    [SerializeField] private MarketEventController market;
    [SerializeField] private InformationWindowController readers;
    [SerializeField] private EventDetailWindow details;
    [SerializeField] private AInteractionGate gate;
    [SerializeField] private GameObject workPanel;
    [SerializeField] private AllInMode allIn;

    private const int SnapshotVersion = 4;

    // 恢复及回滚均失败时，禁止继续游戏。
    public bool RestoreFailedIrrecoverably { get; private set; }

    // ================= 存档数据结构 =================

    [Serializable]
    public class Snapshot
    {
        public int version;

        public TimeController.State time;
        public CardBoardController.State board;
        public MarketEventController.State market;
        public InformationWindowController.State readers;

        public bool hasAllIn;
        public AllInMode.State allIn;
    }

    // ================= 保存条件 =================

    public bool CanCapture =>
        clock && board && cardUI && market && readers &&
        details && gate && workPanel &&
        !RestoreFailedIrrecoverably &&
        !GameSession.IsOver &&
        !gate.IsGameOver &&
        !GameResultPanel.AnyShown &&
        (!GameMode.IsAllIn || allIn != null) &&
        !gate.IsRestoring &&
        !board.SelectionMode &&
        !readers.IsReading &&
        !details.IsOpen &&
        !workPanel.activeInHierarchy;

    // ================= 状态捕获 =================

    private Snapshot CaptureSnapshot()
    {
        return new Snapshot
        {
            version = SnapshotVersion,

            time = clock.CaptureState(),
            board = board.CaptureState(),
            market = market.CaptureState(),
            readers = readers.CaptureState(),

            hasAllIn = GameMode.IsAllIn,

            allIn = GameMode.IsAllIn && this.allIn != null
                ? this.allIn.CaptureState()
                : null
        };
    }

    // 捕获 A 模块状态并转换为 JSON。
    public bool TryCaptureJson(out string json)
    {
        json = "";

        if (!CanCapture) return false;

        var snapshot = CaptureSnapshot();

        if (!Validate(
            snapshot,
            snapshot.market.day,
            GameMode.Selected,
            GameMode.CurrentStyle))
            return false;

        json = JsonUtility.ToJson(snapshot);

        return true;
    }

    // ================= 状态校验 =================

    private bool Validate(
        Snapshot state,
        int expectedDay,
        int modeDays,
        GameMode.Style style)
    {
        return state != null &&
            state.version == SnapshotVersion &&

            // 校验天数模式、玩法模式及日期。
            AStageModeRules.IsValidMode(modeDays, style) &&
            AStageModeRules.IsValidDay(expectedDay, modeDays) &&

            // 检查必要组件。
            clock && board && market && readers &&

            // 检查各模块的内部状态。
            clock.ValidateState(state.time, style) &&
            board.ValidateState(state.board) &&

            // 市场事件同时依据天数及玩法模式校验。
            market.ValidateState(state.market, modeDays, style) &&

            readers.ValidateState(state.readers, modeDays) &&

            // 检查模块之间的日期一致性。
            state.market.day == expectedDay &&
            state.readers.day == expectedDay &&

            // 检查日终状态一致性。
            state.readers.dayEnded == state.board.dayEndSent &&

            // 时间耗尽时必须已经发送日终请求。
            (state.time.remaining > 0 ||
                state.board.dayEndSent) &&

            // ALL IN 模式必须包含对应运行快照。
            (style == GameMode.Style.AllIn
                ? state.hasAllIn &&
                  allIn != null &&
                  allIn.ValidateState(state.allIn)
                : !state.hasAllIn);
    }

    // 显式传入存档所属的天数及玩法模式。
    public bool ValidateJson(
        string json,
        int expectedDay,
        int modeDays,
        GameMode.Style style)
    {
        try
        {
            return Validate(
                JsonUtility.FromJson<Snapshot>(json),
                expectedDay,
                modeDays,
                style);
        }
        catch
        {
            return false;
        }
    }

    // 保留原有双参数接口。
    public bool ValidateJson(string json, int expectedDay)
    {
        return ValidateJson(
            json,
            expectedDay,
            GameMode.Selected,
            GameMode.CurrentStyle);
    }

    // ================= 日终状态校验 =================

    public bool ValidateDayEnd(string json, bool settled)
    {
        try
        {
            var state = JsonUtility.FromJson<Snapshot>(json);

            return state != null &&
                state.version == SnapshotVersion &&
                state.board != null &&
                state.readers != null &&
                state.board.dayEndSent == settled &&
                state.readers.dayEnded == settled;
        }
        catch
        {
            return false;
        }
    }

    // ================= 应用快照 =================

    // 直接恢复数据，不重新执行游戏行为。
    private void ApplySnapshot(
        Snapshot snapshot,
        int modeDays,
        GameMode.Style style)
    {
        // 关闭阅读及事件详情窗口。
        details.Close();
        readers.CloseForRestore();

        // 恢复时间状态。
        clock.RestoreState(snapshot.time, style);

        // 使用存档所属模式恢复市场事件。
        market.RestoreState(
            snapshot.market,
            modeDays,
            style);

        readers.RestoreState(snapshot.readers, modeDays);

        board.RestoreState(snapshot.board);

        // 仅 ALL IN 存档恢复额外计时状态。
        if (snapshot.hasAllIn)
            allIn.RestoreState(snapshot.allIn);

        // 全部状态写入后统一刷新界面。
        cardUI.RefreshAfterRestore(snapshot.board);
        market.RefreshAfterRestore();
        clock.RefreshAfterRestore();
        readers.RefreshAfterRestore();
    }

    // ================= 存档恢复 =================

    public bool TryRestoreJson(
        string json,
        int expectedDay,
        int modeDays,
        GameMode.Style style)
    {
        // 检查必要组件及恢复状态。
        if (!gate || !details || !cardUI || !workPanel ||
            RestoreFailedIrrecoverably)
            return false;

        // 禁止在错误模式的场景中恢复存档。
        if (GameMode.Selected != modeDays ||
            GameMode.CurrentStyle != style)
            return false;

        Snapshot snapshot;
        Snapshot backup;

        try
        {
            // 解析目标存档。
            snapshot = JsonUtility.FromJson<Snapshot>(json);

            // 检查目标存档是否合法。
            if (!Validate(
                snapshot,
                expectedDay,
                modeDays,
                style))
                return false;

            // 只允许在稳定状态恢复存档。
            if (readers.IsReading ||
                details.IsOpen ||
                workPanel.activeInHierarchy)
                return false;

            // 捕获恢复之前的完整状态。
            var current = CaptureSnapshot();

            // 使用 JSON 深拷贝创建独立备份。
            string backupJson = JsonUtility.ToJson(current);

            backup = JsonUtility.FromJson<Snapshot>(backupJson);

            // 检查备份是否合法。
            if (!Validate(
                backup,
                current.market.day,
                modeDays,
                style))
                return false;
        }
        catch (Exception ex)
        {
            Debug.LogError($"[A存档] 恢复前检查失败：{ex}");

            return false;
        }

        // 保留外层原有恢复锁状态。
        bool previous = gate.IsRestoring;

        try
        {
            // 禁止恢复期间执行正常游戏行为。
            gate.SetRestoring(true);

            // 传入完整模式参数恢复目标快照。
            ApplySnapshot(snapshot, modeDays, style);

            gate.SetRestoring(previous);

            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError($"[A存档] 恢复失败：{ex}");

            try
            {
                // 恢复失败时继续保持锁定。
                gate.SetRestoring(true);

                // 使用相同模式规则回滚备份。
                ApplySnapshot(backup, modeDays, style);

                gate.SetRestoring(previous);

                Debug.LogWarning(
                    "[A存档] 已回滚至恢复前状态。");
            }
            catch (Exception rollbackEx)
            {
                // 回滚失败，禁止继续运行不完整的游戏。
                RestoreFailedIrrecoverably = true;

                try
                {
                    gate.SetRestoring(true);
                }
                catch (Exception lockEx)
                {
                    Debug.LogError(lockEx);
                }

                Debug.LogError(
                    $"[A存档] 回滚失败，必须重新进入游戏：{rollbackEx}");
            }

            return false;
        }
    }

    // 保留原有双参数恢复接口。
    public bool TryRestoreJson(string json, int expectedDay)
    {
        return TryRestoreJson(
            json,
            expectedDay,
            GameMode.Selected,
            GameMode.CurrentStyle);
    }
}