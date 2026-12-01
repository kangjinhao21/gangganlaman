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

        // 债务系统：请在 GameRoot 对象上手动挂 DebtController，这样才能在 Inspector 里调数值
        if (GetComponent<DebtController>() == null)
            Debug.LogWarning("[GameRoot] 没有找到 DebtController：请在 GameRoot 上 Add Component → DebtController。");
    }
}
