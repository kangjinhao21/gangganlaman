using System;
using UnityEngine;

public class TimeController : MonoBehaviour
{
    [Header("Test Settings")]
    [SerializeField] private int startingDayTime = 6;

    // 保留 B 的单例接口。
    public static TimeController Instance { get; set; }

    // 当前剩余时间与每日总时间。
    public int Remaining { get; private set; }
    public int DailyMax { get; private set; }

    // 记录当天通过咖啡恢复的行动格数。
    private int coffeeAddedToday;

    // 时间变化、实际扣时及换日事件。
    public event Action<int> TimeChanged;
    public event Action<int> TimeSpent;
    public event Action DayStarted;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        DailyMax = Mathf.Max(1, startingDayTime);
        Remaining = DailyMax;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    // 尝试消耗指定数量的行动时间。
    public bool TrySpend(int cost)
    {
        if (cost <= 0 || Remaining < cost)
            return false;

        Remaining -= cost;

        TimeChanged?.Invoke(Remaining);
        TimeSpent?.Invoke(cost);

        return true;
    }

    // 使用速溶咖啡，每日最多恢复1格。
    public bool TryUseCoffee()
    {
        var board = GetComponent<CardBoardController>();

        if (!isActiveAndEnabled || !board ||
            board.IsDayEnded || Remaining <= 0)
            return false;

        if (coffeeAddedToday >= 1 ||
            Remaining >= DailyMax)
            return false;

        Remaining += 1;
        coffeeAddedToday += 1;

        // 补时不推进市场事件。
        TimeChanged?.Invoke(Remaining);

        return true;
    }

    // 保留 B 的通用补时接口。
    public void GainTime(int amount)
    {
        if (amount <= 0) return;

        Remaining = Mathf.Min(
            DailyMax, Remaining + amount);

        TimeChanged?.Invoke(Remaining);
    }

    // 主动结束当天，清空剩余时间。
    public void ClearRemainingForDayEnd()
    {
        if (Remaining == 0) return;

        Remaining = 0;
        TimeChanged?.Invoke(Remaining);
    }

    // 进入次日并重置每日咖啡额度。
    public void ResetDay(int maxTime)
    {
        DailyMax = Mathf.Max(1, maxTime);
        Remaining = DailyMax;

        coffeeAddedToday = 0;

        DayStarted?.Invoke();
        TimeChanged?.Invoke(Remaining);
    }

    // 咖啡独立测试入口。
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