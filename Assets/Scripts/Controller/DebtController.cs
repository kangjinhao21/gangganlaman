using System;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// 债务：每天计息，超过期限还没还清就宣告破产（游戏结束）。
/// 挂到 GameRoot 同一个对象上即可，不需要额外接线。
/// </summary>
public class DebtController : MonoBehaviour
{
    [Header("策划数值（游戏基础配置表）")]
    [SerializeField] private int initialDebt = 1900;          // 初始欠款
    [SerializeField] private float dailyInterestRate = 0f;    // 每日利率（配置表未启用利息）
    [SerializeField] private int dueDay = 7;                  // 第几天到期（总天数 7）

    public decimal Debt { get; private set; }
    public int Day { get; private set; } = 1;
    public int DueDay => dueDay;
    public bool IsBankrupt { get; private set; }
    public bool IsVictory { get; private set; }

    public event UnityAction<decimal> OnDebtChanged;
    public event UnityAction OnBankrupt;
    public event UnityAction OnVictory;

    private bool subscribed;

    private void Start()
    {
        // 天数模式：默认 7 天，通关后会解锁 21/60/365/无限
        int modeDays = Kurumi.Core.GameMode.Selected;
        dueDay = Kurumi.Core.GameMode.ToDueDay(modeDays);
        initialDebt = Kurumi.Core.GameMode.DebtFor(modeDays);

        Debt = initialDebt;
        OnDebtChanged?.Invoke(Debt);
    }

    private void Update()
    {
        // TimeController 的 Awake 顺序不保证，这里做一次延迟订阅
        if (subscribed || TimeController.Instance == null) return;
        TimeController.Instance.DayStarted += HandleNewDay;
        subscribed = true;
    }

    private void OnDestroy()
    {
        if (subscribed && TimeController.Instance != null)
            TimeController.Instance.DayStarted -= HandleNewDay;
    }

    private void HandleNewDay()
    {
        if (IsBankrupt) return;

        Day++;
        AccrueInterest();
        CheckDue();

        // 天数变了但欠款没变时，UI 也要刷新（否则“距到期 X 天”不会动）
        OnDebtChanged?.Invoke(Debt);
    }

    private void AccrueInterest()
    {
        if (Debt <= 0m || dailyInterestRate <= 0f) return;

        Debt *= 1m + (decimal)dailyInterestRate;
        Debt = Math.Round(Debt, 2, MidpointRounding.AwayFromZero);
        OnDebtChanged?.Invoke(Debt);
    }

    private void CheckDue()
    {
        if (Debt <= 0m || Day <= dueDay) return;

        // 到期后：有钱先自动扣，扣不动就破产
        if (TryRepay(Debt)) return;
        DeclareBankrupt();
    }

    /// <summary>还款（UI 调用）。钱不够返回 false。</summary>
    public bool Repay(decimal amount) => TryRepay(amount);

    private bool TryRepay(decimal amount)
    {
        if (amount <= 0m || Debt <= 0m) return false;

        var economy = StockController.Instance;
        if (economy == null) return false;

        decimal pay = amount > Debt ? Debt : amount;
        if (economy.Money < pay) return false;

        economy.Money -= pay;
        Debt -= pay;
        if (Debt < 0m) Debt = 0m;

        OnDebtChanged?.Invoke(Debt);

        // 规定日期内还清 → 胜利；除无尽模式外还要求杠杆贷款也结清
        if (Debt <= 0m && !IsVictory)
        {
            var margin = UnityEngine.Object
                .FindAnyObjectByType<Kurumi.Economy.MarginAccount>();
            bool loansClear = margin == null || margin.TotalDebt <= 0m;
            bool endless =
                Kurumi.Core.GameMode.Selected == Kurumi.Core.GameMode.Infinite;

            if (loansClear || endless)
            {
                IsVictory = true;
                Debug.Log("[Debt] 债务已还清，游戏胜利。");
                OnVictory?.Invoke();
            }
            else
            {
                Debug.Log("[Debt] 欠款已还清，但贷款尚未结清，暂不结算胜利。");
            }
        }
        return true;
    }

    /// <summary>读档用：把欠款和已过天数直接写回，并清掉胜负标记。</summary>
    public void RestoreState(decimal debtAmount, int dayNumber)
    {
        Debt = debtAmount < 0m ? 0m : debtAmount;
        Day = Mathf.Max(1, dayNumber);
        IsBankrupt = false;
        IsVictory = false;
        OnDebtChanged?.Invoke(Debt);
    }

    /// <summary>阶段校验超时等硬失败：直接进入破产结算。</summary>
    public void ForceBankrupt()
    {
        if (IsVictory) return;
        Debug.LogWarning("[Debt] 强制结束本局。");
        DeclareBankrupt();
    }

    private void DeclareBankrupt()
    {
        if (IsBankrupt) return;
        IsBankrupt = true;
        Debug.LogWarning($"[Debt] 第 {Day} 天债务到期无法偿还，游戏结束。");
        OnBankrupt?.Invoke();
    }
}
