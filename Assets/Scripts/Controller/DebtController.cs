using System;
using UnityEngine;
using UnityEngine.Events;
using Kurumi.Core;
using Kurumi.Economy;
using Kurumi.Save;

/// <summary>主债务、最终还款条件及胜负判定。</summary>
public class DebtController : MonoBehaviour
{
    [Header("策划数值（游戏基础配置表）")]
    [SerializeField] private int initialDebt = 1900;
    [SerializeField] private float dailyInterestRate = 0f;
    [SerializeField] private int dueDay = 7;

    public decimal Debt { get; private set; }
    public int Day { get; private set; } = 1;
    public int DueDay => dueDay;
    public bool IsBankrupt { get; private set; }
    public bool IsVictory { get; private set; }

    public event UnityAction<decimal> OnDebtChanged;
    public event UnityAction OnBankrupt;
    public event UnityAction OnVictory;

    private TimeController subscribedClock;
    private bool initialized;

    private void Start()
    {
        int modeDays = GameMode.Selected;
        dueDay = GameMode.ToDueDay(modeDays);
        initialDebt = GameMode.DebtFor(modeDays);
        Debt = initialDebt;
        initialized = true;
        BindClock();
        OnDebtChanged?.Invoke(Debt);
    }

    private void Update()
    {
        BindClock();
    }

    private void BindClock()
    {
        var clock = TimeController.Instance;
        if (clock == subscribedClock) return;
        if (subscribedClock != null)
            subscribedClock.DayStarted -= HandleNewDay;
        subscribedClock = clock;
        if (subscribedClock != null)
            subscribedClock.DayStarted += HandleNewDay;
    }

    private void LateUpdate()
    {
        // 主债务先还清、贷款或杠杆后结清时，也要重新判断胜利。
        // 读档、暂停、结局期间不执行新的胜负结算。
        if (CanSettleNow()) TryCompleteVictory();
    }

    private void OnDestroy()
    {
        if (subscribedClock != null)
            subscribedClock.DayStarted -= HandleNewDay;
    }

    private bool CanSettleNow()
    {
        if (!initialized || IsBankrupt || IsVictory ||
            GameSession.IsOver || GameResultPanel.AnyShown ||
            SaveSystem.PendingRestore || Time.timeScale <= 0f)
            return false;

        var gate = FindAnyObjectByType<AInteractionGate>();
        return gate == null || gate.CanAct;
    }

    // 唯一的阶段校验与最终还款资产口径。
    // 杠杆权益已扣除融资本金，不再重复扣除 BorrowedCapital。
    // 原有平仓规则不追缴负权益，因此按可兑现权益（最低为0）计算。
    public static bool TryGetNetAssets(out decimal assets)
    {
        assets = 0m;
        var economy = StockController.Instance;
        if (economy == null || economy.Stock == null) return false;

        assets = economy.Money + economy.Stock.has * economy.Stock.price;
        if (GameMode.IsAllIn)
        {
            var margin = MarginAccount.Instance;
            if (margin == null) return false;
            assets -= margin.TotalDebt;
            if (margin.LeverOpen)
                assets += Math.Max(0m, margin.Equity);
        }
        return true;
    }

    // 长周期 ALL IN 只在最后七天且净资产足够时允许主动还主债务。
    public bool CanEnterFinalRepayment()
    {
        if (!initialized || IsBankrupt || IsVictory || Debt <= 0m ||
            GameSession.IsOver || GameResultPanel.AnyShown)
            return false;
        if (!CreditEconomy.Enabled) return true;
        int daysLeft = dueDay - Day;
        return daysLeft >= 0 && daysLeft <= 6 &&
            TryGetNetAssets(out decimal assets) && assets >= Debt;
    }

    // 主债务结清后，不再执行阶段校验，只等待剩余贷款和杠杆结清。
    public bool CanRunStageCheck => initialized && CreditEconomy.Enabled &&
        !IsBankrupt && !IsVictory && Debt > 0m &&
        !GameSession.IsOver && !GameResultPanel.AnyShown &&
        !CanEnterFinalRepayment();

    // 保留无限期模式原有胜利规则。
    public bool HasOutstandingFinancing
    {
        get
        {
            if (!GameMode.IsAllIn || GameMode.Selected == GameMode.Infinite)
                return false;
            var margin = MarginAccount.Instance;
            return margin == null || margin.TotalDebt > 0m || margin.LeverOpen;
        }
    }

    private void HandleNewDay()
    {
        if (!initialized || IsBankrupt || IsVictory || GameSession.IsOver) return;
        Day++;
        AccrueInterest();
        CheckDue();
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
        if (Day <= dueDay || IsBankrupt || IsVictory) return;

        // 沿用到期后自动扣除主债务的规则；未结清融资则不能通关。
        if (HasOutstandingFinancing)
        {
            DeclareBankrupt();
            return;
        }
        if (Debt > 0m && !TryRepayInternal(Debt))
        {
            DeclareBankrupt();
            return;
        }
        TryCompleteVictory();
    }

    /// <summary>主动还款统一由业务层验证，不能绕过界面条件。</summary>
    public bool Repay(decimal amount)
    {
        if (!CanSettleNow() || !CanEnterFinalRepayment()) return false;
        if (CreditEconomy.Enabled && amount < Debt) return false;
        if (!TryRepayInternal(amount)) return false;
        TryCompleteVictory();
        return true;
    }

    private bool TryRepayInternal(decimal amount)
    {
        if (amount <= 0m || Debt <= 0m) return false;
        var economy = StockController.Instance;
        if (economy == null) return false;
        decimal pay = Math.Min(amount, Debt);
        if (economy.Money < pay) return false;

        economy.Money -= pay;
        Debt -= pay;
        OnDebtChanged?.Invoke(Debt);
        return true;
    }

    private void TryCompleteVictory()
    {
        if (!initialized || IsVictory || IsBankrupt || Debt > 0m ||
            GameSession.IsOver || GameResultPanel.AnyShown ||
            HasOutstandingFinancing)
            return;

        IsVictory = true;
        Debug.Log("[Debt] 债务已结清，游戏胜利。");
        OnVictory?.Invoke();
    }

    /// <summary>读档只恢复数据，待事务结束后再判断胜负。</summary>
    public void RestoreState(decimal debtAmount, int dayNumber)
    {
        Debt = Math.Max(0m, debtAmount);
        Day = Mathf.Max(1, dayNumber);
        IsBankrupt = false;
        IsVictory = false;
        OnDebtChanged?.Invoke(Debt);
    }

    public void ForceBankrupt()
    {
        if (IsVictory || GameSession.IsOver) return;
        Debug.LogWarning("[Debt] 强制结束本局。");
        DeclareBankrupt();
    }

    private void DeclareBankrupt()
    {
        if (IsBankrupt || IsVictory || GameSession.IsOver) return;
        IsBankrupt = true;
        Debug.LogWarning($"[Debt] 第 {Day} 天债务或阶段校验未达标，游戏结束。");
        OnBankrupt?.Invoke();
    }
}
