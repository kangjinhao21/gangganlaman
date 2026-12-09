using UnityEngine;

/// <summary>
/// 场景入口：创建唯一的 PlayerModel，注入给各个 Controller。
/// 所有经济数据只有这一份，Controller 之间不互相 new。
/// </summary>
public class GameRoot : MonoBehaviour
{
    [Header("测试参数（策划确认后替换）")]
    [SerializeField] private int startingMoney = 1000;

    PlayerModel playerModel;

    /// <summary>全局唯一的玩家数据，存档系统要靠它读写。</summary>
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
        // 进游戏场景 = 新开一局（读档除外）：清掉上一局残留的静态道具效果，
        // 否则商店扩容/背包扩容之类的加成会跨局叠加（表现为「重开后还是 5 个商品」）。
        if (!Kurumi.Save.SaveSystem.PendingRestore)
        {
            Kurumi.Core.AllModeEffects.ResetForNewGame();
            Kurumi.Economy.CreditEconomy.ResetForNewGame();
            Kurumi.Core.AllInClock.ResetForNewGame();
        }

        if (StockController.Instance != null) StockController.Instance.InitPlayerModel(playerModel);
        if (WorkController.Instance != null) WorkController.Instance.InitPlayerModel(playerModel);
        if (BackpackController.Instance != null) BackpackController.Instance.InitPlayerModel(playerModel);

        // 债务系统：DebtController 挂在场景里任意物体上都可以（它自己找 StockController 扣钱）
        if (FindAnyObjectByType<DebtController>() == null)
            Debug.LogWarning("[GameRoot] 场景里没有 DebtController：请新建空物体并 Add Component → DebtController。");
    }
}
