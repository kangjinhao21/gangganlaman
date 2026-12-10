using System;
using UnityEngine;

public partial class TimeController : MonoBehaviour
{
    [Header("每日行动时间")]
    [SerializeField] private int startingDayTime = 12;

    [SerializeField] private AInteractionGate interactionGate;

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

    // 保留原有扣时接口。
    public bool TrySpend(int cost)
    {
        return TrySpend(cost, null);
    }

    // 成功扣时后，在推进市场事件之前执行结算。
    public bool TrySpend(int cost, Action onCommitted)
    {
        if (!isActiveAndEnabled ||
            !interactionGate ||
            !interactionGate.CanAct ||
            cost <= 0 ||
            Remaining < cost)
        {
            return false;
        }

        Remaining -= cost;

        // 扣时成功后执行翻牌及印记结算。
        onCommitted?.Invoke();

        if (Kurumi.Core.GameMode.IsAllIn)
            Kurumi.UI.AllInMode.ResumeAfterAction();

        TimeChanged?.Invoke(Remaining);
        TimeSpent?.Invoke(cost);

        return true;
    }

    // 使用速溶咖啡，每日最多恢复1格。
    public bool TryUseCoffee()
    {
        var board = GetComponent<CardBoardController>();

        if (!isActiveAndEnabled ||
            !interactionGate ||
            !interactionGate.CanAct ||
            !board ||
            board.IsDayEnded ||
            Remaining <= 0)
        {
            return false;
        }

        if (coffeeAddedToday >= 1 ||
            Remaining >= DailyMax)
        {
            return false;
        }

        Remaining += 1;
        coffeeAddedToday += 1;

        // 补时不推进市场事件。
        TimeChanged?.Invoke(Remaining);

        return true;
    }

    // 永久提高每日时间上限（TT4 协议）。
    public void AddDailyMax(int delta)
    {
        if (delta == 0)
            return;

        DailyMax = Mathf.Max(1, DailyMax + delta);

        Remaining = Mathf.Clamp(
            Remaining + delta,
            0,
            DailyMax);

        TimeChanged?.Invoke(Remaining);
    }

    // 立刻回满今天的时间（TT2 协议）。
    public void RefillToday()
    {
        if (Remaining == DailyMax)
            return;

        Remaining = DailyMax;

        TimeChanged?.Invoke(Remaining);
    }

    // 保留 B 的通用补时接口。
    public void GainTime(int amount)
    {
        if (amount == 1)
            TryUseCoffee();
    }

    // 主动结束当天，清空剩余时间。
    public void ClearRemainingForDayEnd()
    {
        if (Remaining == 0)
            return;

        Remaining = 0;

        TimeChanged?.Invoke(Remaining);
    }

    // 进入次日并重置每日咖啡额度。
    public void ResetDay(int maxTime)
    {
        DailyMax = Mathf.Max(1, maxTime);
        Remaining = DailyMax;

        coffeeAddedToday = 0;

        Kurumi.UI.AllInMode.ResumeAfterAction();

        DayStarted?.Invoke();
        TimeChanged?.Invoke(Remaining);
    }
}