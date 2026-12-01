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

    public event UnityAction OnWorkCountChanged;

    PlayerModel playerModel;

    public int IncomePerWork => incomePerWork;
    public int TimeCostPerWork => timeCostPerWork;
    public int DailyMaxWorks => dailyMaxWorks;

    public int WorkCount
    {
        get => playerModel.WorkCount;
        set
        {
            playerModel.WorkCount = value;
            OnWorkCountChanged?.Invoke();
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
        playerModel = new PlayerModel();
    }

    public void InitPlayerModel(PlayerModel model)
    {
        if (model != null) playerModel = model;
    }

    /// <summary>
    /// 资格检查，**无副作用**：次数够、时间够、不在结算期。
    /// A 侧的打工窗口在弹插画/进度条之前调它。
    /// </summary>
    public bool CanWork()
    {
        if (playerModel == null) return false;
        if (Kurumi.Integration.GameBridge.DayLocked) return false;   // 日终结算后不能继续行动
        if (playerModel.WorkCount <= 0) return false;

        var clock = TimeController.Instance;
        return clock != null && clock.Remaining >= timeCostPerWork;
    }

    /// <summary>工资入账，不做资格校验；调用方需先保证 CanWork() 为 true。</summary>
    public bool CreditWorkIncome(int amount)
    {
        if (playerModel == null || amount <= 0) return false;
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
        // 已经由 A 侧接管资格检查与发钱：这里只驱动回调，不自扣时间
        if (checkHandler != null)
        {
            if (!checkHandler()) return false;
            if (!ConsumeWorkCount()) return false;
            creditHandler?.Invoke(incomePerWork);
            return true;
        }

        if (!CanWork()) return false;

        var clock = TimeController.Instance;
        if (clock == null || !clock.TrySpend(timeCostPerWork)) return false;

        CreditWorkIncome(incomePerWork);
        ConsumeWorkCount();
        return true;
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

    public void UnbindWorkHandler()
    {
        checkHandler = null;
        creditHandler = null;
    }
}
