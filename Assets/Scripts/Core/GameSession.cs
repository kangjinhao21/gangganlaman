using UnityEngine;

/// <summary>
/// 一局游戏的业务级状态标记（不是"面板有没有显示"这种表现层判断）。
///
/// 用途：
/// 1. B 自己判断"这局已经结束了"，别再靠 GameResultPanel 的显示状态猜；
/// 2. A 的 AInteractionGate 需要一个业务终局位——接入时直接
///    gate.SetGameOver(GameSession.IsOver) 即可，不用改 B 的面板。
///
/// 注意：这是静态状态，换场景/重开必须先 Reset，否则会像
/// GameResultPanel.AnyShown 那样残留到下一局（我们踩过这个坑）。
/// </summary>
public static class GameSession
{
    /// <summary>这一局是否已经有结局（胜利 / 暴富 / 破产）。</summary>
    public static bool IsOver { get; private set; }

    /// <summary>结局类型，供结算/存档/调试使用。</summary>
    public static string EndingKind { get; private set; } = "";

    public static void SetOver(string kind)
    {
        IsOver = true;
        EndingKind = string.IsNullOrEmpty(kind) ? "结束" : kind;
    }

    public static void Reset()
    {
        IsOver = false;
        EndingKind = "";
    }

    /// <summary>新的游戏场景加载完成时自动复位，避免跨局残留。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnDomainLoad()
    {
        Reset();
    }

    /// <summary>每次进入游戏场景（含"重开一局"）都复位一次。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void ResetOnSceneLoad()
    {
        Reset();
    }
}
