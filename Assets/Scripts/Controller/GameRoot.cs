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

    private void Awake()
    {
        playerModel = new PlayerModel();
        playerModel.Money = startingMoney;
        playerModel.Stock = new Stock();
    }

    private void Start()
    {
        if (StockController.Instance != null) StockController.Instance.InitPlayerModel(playerModel);
        if (WorkController.Instance != null) WorkController.Instance.InitPlayerModel(playerModel);
        if (BackpackController.Instance != null) BackpackController.Instance.InitPlayerModel(playerModel);

        // 债务系统：没有手动挂载时自动补一个，保证有失败条件
        var debt = GetComponent<DebtController>();
        if (debt == null) debt = gameObject.AddComponent<DebtController>();

        // 债务 HUD：运行时生成，不需要改场景
        var hud = GetComponent<DebtHud>();
        if (hud == null) hud = gameObject.AddComponent<DebtHud>();
        hud.Bind(debt, StockController.Instance);
    }
}
