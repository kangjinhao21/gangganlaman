using UnityEngine;

/// <summary>场景入口：创建唯一的 PlayerModel，注入给各个 Controller。</summary>
public class GameRoot : MonoBehaviour
{
    [Header("测试参数（策划确认后替换）")]
    [SerializeField] private int startingMoney = 1000;
    PlayerModel playerModel;
    public static PlayerModel CurrentPlayer { get; private set; }

    private void Awake()
    {
        playerModel = new PlayerModel();
        CurrentPlayer = playerModel;
        playerModel.Money = startingMoney;
        playerModel.Stock = new Stock();
    }

    private void Start()
    {
        // 静态状态统一由 NewRunReset 在进入游戏场景前或 sceneLoaded 中清理。
        // 不再重复重置，避免已初始化的控制器与静态字段不一致。
        if (StockController.Instance != null) StockController.Instance.InitPlayerModel(playerModel);
        if (WorkController.Instance != null) WorkController.Instance.InitPlayerModel(playerModel);
        if (BackpackController.Instance != null) BackpackController.Instance.InitPlayerModel(playerModel);

        if (FindAnyObjectByType<DebtController>() == null)
            Debug.LogWarning("[GameRoot] 场景里没有 DebtController：请新建空物体并 Add Component → DebtController。");
    }
}
