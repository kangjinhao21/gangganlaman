using UnityEngine;
using UnityEngine.Events;

/// <summary>商店：刷新货架、校验余额与容量、扣款入库。</summary>
public class ShopController : MonoBehaviour
{
    [SerializeField] private int shopItemsNum = 3;
    [Tooltip("勾上后，未到解锁天数的道具买不了")]
    [SerializeField] private bool enforceUnlockDay = true;

    /// <summary>当前是第几天；场景里没有 GameBridge 时按第 1 天算。</summary>
    public static int CurrentDay()
    {
        var bridge = Object.FindAnyObjectByType<Kurumi.Integration.GameBridge>();
        return bridge != null ? bridge.CurrentDay : 1;
    }

    public int ShopItemsNum => shopItemsNum;
    public static ShopController Instance { get; set; }

    public event UnityAction<ShopItems> OnUpdateItemDes;
    public event UnityAction OnUpdateItemButton;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    public void UpdateItemDes(ShopItems items) => OnUpdateItemDes?.Invoke(items);
    public void UpdateItemButton() => OnUpdateItemButton?.Invoke();

    /// <summary>买一件物品：校验余额与容量 → 入库 → 扣钱。</summary>
    public bool BuyItem(BackpackItemData item)
    {
        if (item == null || item.itemData == null)
        {
            Debug.LogWarning("[Shop] 物品数据为空，无法购买。");
            return false;
        }
        if (Kurumi.Integration.GameBridge.DayLocked)
        {
            Debug.LogWarning("[Shop] 当天已结算，进入次日之前不能购买。");
            return false;
        }

        var stock = StockController.Instance;
        var bag = BackpackController.Instance;
        if (stock == null || bag == null)
        {
            Debug.LogWarning($"[Shop] 缺少依赖：StockController={stock != null}, BackpackController={bag != null}");
            return false;
        }

        if (enforceUnlockDay && !item.itemData.IsUnlocked(CurrentDay()))
        {
            Debug.LogWarning($"[Shop] 还没解锁：{item.itemData.itemName} 需要第 {item.itemData.unlockDay} 天，当前第 {CurrentDay()} 天。");
            return false;
        }

        decimal price = (decimal)item.itemData.price;
        if (price < 0m || stock.Money < price)
        {
            Debug.LogWarning($"[Shop] 余额不足：现金={stock.Money}，价格={price}");
            return false;
        }

        // AddItem 内部会再校验一次容量；失败则不扣钱
        if (!bag.AddItem(item))
        {
            Debug.LogWarning($"[Shop] 背包放不下：已用={bag.UsedCapacity}，容量={bag.BackpackCapacity}，物品体积={item.itemData.size}");
            return false;
        }

        stock.Money -= price;
        Debug.Log($"[Shop] 购买成功：{item.itemData.itemName}，花费 {price}，余额 {stock.Money}");
        return true;
    }
}
