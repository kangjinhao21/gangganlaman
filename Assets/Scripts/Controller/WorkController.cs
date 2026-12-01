using UnityEngine;
using UnityEngine.Events;

/// <summary>打工：消耗行动时间换现金，每天次数有限。</summary>
public class WorkController : MonoBehaviour
{
    public static WorkController Instance { get; set; }

    [Header("测试参数（策划确认后替换）")]
    [SerializeField] private int incomePerWork = 100;   // 每次打工收入
    [SerializeField] private int timeCostPerWork = 1;   // 每次打工消耗的时间格

    public event UnityAction OnWorkCountChanged;

    PlayerModel playerModel;

    public int IncomePerWork => incomePerWork;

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

    /// <summary>打一次工：次数够、时间够、不在结算期才能成功。</summary>
    public bool Work()
    {
        if (playerModel == null) return false;
        if (Kurumi.Integration.GameBridge.DayLocked) return false;   // 日终结算后不能继续行动
        if (playerModel.WorkCount <= 0) return false;

        var clock = TimeController.Instance;
        if (clock == null || !clock.TrySpend(timeCostPerWork)) return false;

        playerModel.Money += incomePerWork;
        WorkCount = playerModel.WorkCount - 1;
        return true;
    }
}
