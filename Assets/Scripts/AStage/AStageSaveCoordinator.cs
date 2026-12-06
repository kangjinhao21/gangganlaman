using System;
using UnityEngine;

// A 只提供快照，真正文件读写仍由 B 的 SaveSystem 负责。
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
    // 恢复与回滚均失败时，禁止继续操作当前游戏。
    public bool RestoreFailedIrrecoverably { get; private set; }
    [Serializable]
    public class Snapshot
    {
        public int version;
        public TimeController.State time;
        public CardBoardController.State board;
        public MarketEventController.State market;
        public InformationWindowController.State readers;
    }
    public bool CanCapture =>
    clock && board && cardUI && market && readers &&
    details && gate && workPanel &&
    !RestoreFailedIrrecoverably &&
    !gate.IsRestoring &&
    !readers.IsReading &&
    !details.IsOpen &&
    !workPanel.activeInHierarchy;
    public bool TryCaptureJson(out string json)
    {
        json = "";
        if (!CanCapture) return false;
        var snapshot = new Snapshot
        {
            version = 3,
            time = clock.CaptureState(),
            board = board.CaptureState(),
            market = market.CaptureState(),
            readers = readers.CaptureState()
        };
        if (!Validate(snapshot, snapshot.market.day)) return false;
        json = JsonUtility.ToJson(snapshot);
        return true;
    }
    private bool Validate(Snapshot state, int expectedDay)
    {
        return state != null && state.version == 3 && clock && board && market && readers &&
            clock.ValidateState(state.time) && board.ValidateState(state.board) &&
            market.ValidateState(state.market) && readers.ValidateState(state.readers) &&
            state.market.day == expectedDay && state.readers.day == expectedDay &&
            state.readers.dayEnded == state.board.dayEndSent &&
            (state.time.remaining > 0 || state.board.dayEndSent);
    }
    public bool ValidateJson(string json, int expectedDay)
    {
        try { return Validate(JsonUtility.FromJson<Snapshot>(json), expectedDay); }
        catch { return false; }
    }

    // 直接恢复各模块的数据，不重新执行游戏行为。
    private void ApplySnapshot(Snapshot snapshot)
    {
        details.Close();
        readers.CloseForRestore();

        clock.RestoreState(snapshot.time);
        market.RestoreState(snapshot.market);


        readers.RestoreState(snapshot.readers);
        board.RestoreState(snapshot.board);

        cardUI.RefreshAfterRestore(snapshot.board);
        market.RefreshAfterRestore();
        clock.RefreshAfterRestore();
        readers.RefreshAfterRestore();
    }

    public bool TryRestoreJson(string json, int expectedDay)
    {
        // 检查必要组件及当前恢复状态。
        if (!gate || !details || !cardUI || !workPanel ||
            RestoreFailedIrrecoverably)
            return false;

        Snapshot snapshot;
        Snapshot backup;

        try
        {
            // 解析并校验目标存档。
            snapshot = JsonUtility.FromJson<Snapshot>(json);

            if (!Validate(snapshot, expectedDay))
                return false;

            // 只允许从稳定状态恢复。
            if (readers.IsReading || details.IsOpen ||
                workPanel.activeInHierarchy)
                return false;

            // 保存当前 A 模块的完整状态。
            var current = new Snapshot
            {
                version = 3,
                time = clock.CaptureState(),
                board = board.CaptureState(),
                market = market.CaptureState(),
                readers = readers.CaptureState()
            };

            // 通过 JSON 创建独立副本，避免共享文章对象引用。
            string backupJson = JsonUtility.ToJson(current);
            backup = JsonUtility.FromJson<Snapshot>(backupJson);

            if (!Validate(backup, current.market.day))
                return false;
        }
        catch (Exception ex)
        {
            Debug.LogError($"[A存档] 恢复前检查失败：{ex}");
            return false;
        }

        // 保留 B 外层原有的恢复锁状态。
        bool previous = gate.IsRestoring;

        try
        {
            gate.SetRestoring(true);

            ApplySnapshot(snapshot);

            gate.SetRestoring(previous);

            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError($"[A存档] 恢复失败：{ex}");

            try
            {
                // 保持锁定，恢复操作前的 A 状态。
                gate.SetRestoring(true);

                ApplySnapshot(backup);

                gate.SetRestoring(previous);

                Debug.LogWarning("[A存档] 已回滚至恢复前状态。");
            }
            catch (Exception rollbackEx)
            {
                // 回滚失败，不允许继续操作当前游戏。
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
                    $"[A存档] 回滚失败，必须重新进入游戏：{rollbackEx}"
                );
            }

            return false;
        }
    }
}
