using System;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// 打工：消耗行动时间换现金，每天次数有限。
/// 数值来源：《游戏基础配置表》Sheet2 —— 打工耗时 3 格、打工收益 50 元、每日打工上限 2 次。
/// </summary>
public class WorkController : MonoBehaviour
{
    public static WorkController Instance { get; set; }

    [Header("策划数值（游戏基础配置表）")]
    [SerializeField] private int incomePerWork = 50;    // 每次打工收入
    [SerializeField] private int timeCostPerWork = 3;   // 每次打工消耗的时间格
    [SerializeField] private int dailyMaxWorks = 2;     // 每日打工上限
    [SerializeField] private CardBoardController board;
    [SerializeField] private Kurumi.Integration.GameBridge bridge;

    public event UnityAction OnWorkCountChanged;

    PlayerModel playerModel;
    private bool executing;

    public int IncomePerWork => incomePerWork;
    public int TimeCostPerWork => timeCostPerWork;
    public int DailyMaxWorks => dailyMaxWorks;

    public int WorkCount
    {
        get => playerModel != null ? playerModel.WorkCount : 0;
        set
        {
            if (playerModel != null) playerModel.WorkCount = value;
        }
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        InitPlayerModel(new PlayerModel());
    }

    public void InitPlayerModel(PlayerModel model)
    {
        if (model == null) return;
        if (playerModel != null) playerModel.OnWorkCountChanged -= ForwardWorkCount;
        playerModel = model;
        playerModel.OnWorkCountChanged += ForwardWorkCount;
    }

    private void ForwardWorkCount() => OnWorkCountChanged?.Invoke();

    private void OnDestroy()
    {
        if (playerModel != null) playerModel.OnWorkCountChanged -= ForwardWorkCount;
        if (Instance == this) Instance = null;
    }

    /// <summary>
    /// 资格检查，**无副作用**：次数够、时间够、不在结算期。
    /// A 侧的打工窗口在弹插画/进度条之前调它。
    /// </summary>
    public bool CanWork()
    {
        if (!isActiveAndEnabled || playerModel == null ||
            incomePerWork <= 0 || timeCostPerWork <= 0) return false;
        if (Kurumi.Integration.GameBridge.DayLocked) return false;   // 日终结算后不能继续行动
        if (bridge && !bridge.CanAct) return false;
        if (playerModel.WorkCount <= 0) return false;

        var clock = TimeController.Instance;
        var dayBoard = board ? board : clock ? clock.GetComponent<CardBoardController>() : null;
        return clock != null && clock.isActiveAndEnabled &&
               (!dayBoard || !dayBoard.IsDayEnded) && clock.Remaining >= timeCostPerWork;
    }

    /// <summary>工资入账，不做资格校验；调用方需先保证 CanWork() 为 true。</summary>
    public bool CreditWorkIncome(int amount)
    {
        if (playerModel == null || amount <= 0) return false;
        amount = Kurumi.Core.AllModeEffects.AdjustWorkIncome(amount, Kurumi.Economy.MarginAccount.Instance != null
            ? Kurumi.Economy.MarginAccount.Instance.TotalAssets
            : playerModel.Money);
        playerModel.Money += amount;
        return true;
    }

    /// <summary>扣掉一次打工次数（A 侧在扣除时间格之后调用）。</summary>
    public bool ConsumeWorkCount()
    {
        if (playerModel == null || playerModel.WorkCount <= 0) return false;
        WorkCount = playerModel.WorkCount - 1;
        return true;
    }

    /// <summary>自己完成一次完整打工（扣时间格 + 发工资 + 扣次数）。保留给现有 UI 用。</summary>
    public bool Work()
    {
        if (executing || !CanWork()) return false;
        var clock = TimeController.Instance;
        executing = true;
        try
        {
            // 保留 B 的外部回调接口；正式场景使用下面的统一结算分支。
            if (checkHandler != null)
            {
                if (!checkHandler()) return false;
                if (!ConsumeWorkCount()) return false;
                creditHandler?.Invoke(incomePerWork);
            }
            else
            {
                if (!clock.TrySpend(timeCostPerWork)) return false;
                CreditWorkIncome(incomePerWork);
                ConsumeWorkCount();
            }

            // 工资必须先入账，末次打工触发的日终快照才能包含这笔收入。
            var dayBoard = board ? board : clock.GetComponent<CardBoardController>();
            if (clock.Remaining == 0 && dayBoard) dayBoard.RequestEndDay();
            return true;
        }
        finally { executing = false; }
    }

    // ================= 与 A 侧的绑定接口 =================

    Func<bool> checkHandler;
    Action<int> creditHandler;

    public bool IsBoundToExternal => checkHandler != null;

    /// <summary>
    /// 按《第三阶段 B 分工》的约定，由 A 侧把"能不能打工"和"发工资"交给 B：
    /// A 调 BindWorkHandler(check, credit)，B 在 Work() 里先 check() 再 credit(工资额)。
    /// check 返回 false 表示条件不足（次数/时间/结算期），credit 负责真正入账。
    /// </summary>
    public void BindWorkHandler(Func<bool> check, Action<int> credit)
    {
        if (check == null || credit == null)
        {
            Debug.LogWarning("[Work] BindWorkHandler 收到空引用，绑定无效。");
            return;
        }

        checkHandler = check;
        creditHandler = credit;
        Debug.Log("[Work] 已绑定 A 侧的打工回调（check + credit）。");
    }

    /// <summary>读档用：直接写回今日已打工次数。</summary>
    public void RestoreWorkCount(int count)
    {
        if (playerModel == null) return;
        playerModel.WorkCount = Mathf.Clamp(count, 0, dailyMaxWorks);
        OnWorkCountChanged?.Invoke();
    }

    public void UnbindWorkHandler()
    {
        checkHandler = null;
        creditHandler = null;
    }
}
