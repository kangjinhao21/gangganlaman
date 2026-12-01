using System;
using UnityEngine;

public class TimeController : MonoBehaviour
{
    // 每天的初始时间，可在 Unity Inspector 中修改
    [Header("Test Settings")]
    [SerializeField] private int startingDayTime = 6;

    // 当前剩余时间
    public int Remaining { get; private set; }

    // 当天的总时间
    public int DailyMax { get; private set; }

    // 记录当天通过速溶咖啡(道具)恢复的行动格数。
    private int coffeeAddedToday;

    // 时间变化事件，用于通知 UI 更新
    public event Action<int> TimeChanged;
    public event Action<int> TimeSpent; // 成功扣时后，把实际扣掉的格数传给事件系统。
    public event Action DayStarted; // 新一天的时间重置后，通知各系统换日。

    // 游戏对象初始化时执行
    private void Awake()
    {
        // 确保每天至少有 1 格时间
        DailyMax = Mathf.Max(1, startingDayTime);
        Remaining = DailyMax;
    }

    // 尝试消耗指定数量的时间
    public bool TrySpend(int cost)
    {
        // 消耗值无效或时间不足时，拒绝操作
        if (cost <= 0 || Remaining < cost) return false;

        // 扣除时间
        Remaining -= cost;

        // 通知其他系统时间已改变
        TimeChanged?.Invoke(Remaining);
        TimeSpent?.Invoke(cost);
        return true;
    }

    // 使用速溶咖啡，成功返回 true。
    public bool TryUseCoffee()
    {
        var board = GetComponent<CardBoardController>();

        // 当天结束或时间耗尽时禁止使用。
        if (!isActiveAndEnabled || !board ||
            board.IsDayEnded || Remaining <= 0)
            return false;

        // 每日最多恢复 1 格。
        if (coffeeAddedToday >= 1)
            return false;

        // 暂时禁止满格使用。
        if (Remaining >= DailyMax)
            return false;

        Remaining += 1;
        coffeeAddedToday += 1;

        // 只更新时间显示，不推进市场事件。
        TimeChanged?.Invoke(Remaining);

        return true;
    }

    // 主动结束当天：清空余时，让时间文字和进度条同步刷新。
    public void ClearRemainingForDayEnd()
    {
        if (Remaining == 0) return;
        Remaining = 0;
        TimeChanged?.Invoke(Remaining);
    }

    // 进入新的一天时重置时间。
    public void ResetDay(int maxTime)
    {
        DailyMax = Mathf.Max(1, maxTime);
        Remaining = DailyMax;

        // 重置每日咖啡使用额度。
        coffeeAddedToday = 0;

        DayStarted?.Invoke();
        TimeChanged?.Invoke(Remaining);
    }

    // 仅供 Unity Inspector 独立测试。
    [ContextMenu("测试：使用速溶咖啡")]
    private void DebugUseCoffee()
    {
        if (!Application.isPlaying) return;

        bool success = TryUseCoffee();

        Debug.Log(success
            ? $"咖啡使用成功，剩余时间：{Remaining}"
            : "咖啡使用失败");
    }
}