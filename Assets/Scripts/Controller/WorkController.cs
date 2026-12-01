using UnityEngine;
using UnityEngine.Events;

/// <summary>打工的唯一结算入口：次数、扣时、入账，再请求日终。</summary>
public class WorkController : MonoBehaviour
{
    public static WorkController Instance { get; set; }
    [Header("正式打工参数")]
    [SerializeField] private int incomePerWork = 50;
    [SerializeField] private int timeCostPerWork = 3;
    [SerializeField] private CardBoardController board;
    [SerializeField] private Kurumi.Integration.GameBridge bridge;
    public event UnityAction OnWorkCountChanged;
    private PlayerModel playerModel;
    private bool executing;
    public int IncomePerWork => incomePerWork;
    public int WorkCount
    {
        get => playerModel.WorkCount;
        set => playerModel.WorkCount = value;
    }
    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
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
    public bool Work()
    {
        if (!isActiveAndEnabled || executing || playerModel == null || WorkCount <= 0 ||
            Kurumi.Integration.GameBridge.DayLocked || (bridge && !bridge.CanAct) ||
            (board && board.IsDayEnded) || incomePerWork <= 0 || timeCostPerWork <= 0)
            return false;
        var clock = TimeController.Instance;
        if (!clock) return false;
        executing = true;
        try
        {
            if (!clock.TrySpend(timeCostPerWork)) return false;
            playerModel.Money += incomePerWork;
            WorkCount--;
            // A 补充的耗尽时间收日能力：工资先入账，结算快照才包含本次工资。
            var dayBoard = board ? board : clock.GetComponent<CardBoardController>();
            if (clock.Remaining == 0 && dayBoard) dayBoard.RequestEndDay();
            return true;
        }
        finally { executing = false; }
    }
}
