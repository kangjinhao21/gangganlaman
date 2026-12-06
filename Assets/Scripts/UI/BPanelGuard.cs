using UnityEngine;

/// <summary>
/// B 侧面板（商店 / 背包 / 打工 / 暂停）打开前的统一守卫。
/// A 的窗口（阅读器、事件详情）或另一块 B 面板已经开着时，不再叠第二层。
/// 判定完全依赖 A 的 AInteractionGate：
///   - CanAct      = 未在读档、未终局、未出结局面板、timeScale > 0
///   - AnyWindowOpen = A 用 TryOpen 注册的窗口 或 otherPanels 里任一面板处于激活
/// 注意：这里只做"能不能开"的准入，不调用 gate.TryOpen——TryOpen 会关掉
/// DesktopRoot 的 raycast，而 B 的面板就在 DesktopRoot 下面，注册了反而点不动。
/// </summary>
public static class BPanelGuard
{
    /// <summary>能开返回 true；不能开返回 false，并可选地给出原因。</summary>
    public static bool CanOpenPanel(out string reason)
    {
        reason = null;
        AInteractionGate gate = Object.FindAnyObjectByType<AInteractionGate>();
        if (gate == null) return true;   // 老场景没有 gate，保持原行为

        if (!gate.CanAct)
        {
            reason = gate.IsRestoring ? "正在读档，请稍候。"
                : gate.IsGameOver ? "本局已经结束。"
                : "现在不能操作。";
            return false;
        }

        if (gate.AnyWindowOpen)
        {
            reason = "先关掉当前打开的窗口。";
            return false;
        }

        return true;
    }

    public static bool CanOpenPanel() => CanOpenPanel(out _);
}
