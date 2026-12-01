using UnityEngine;
using UnityEngine.Events;

/// <summary>商店：刷新货架、校验余额与容量、扣款入库。</summary>
public class ShopController : MonoBehaviour
{
    [SerializeField] private int shopItemsNum = 3;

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
        if (item == null || item.itemData == null) return false;
        if (Kurumi.Integration.GameBridge.DayLocked) return false;   // 日终结算后不能买东西

        var stock = StockController.Instance;
        var bag = BackpackController.Instance;
        if (stock == null || bag == null) return false;

        decimal price = (decimal)item.itemData.price;
        if (price < 0m || stock.Money < price) return false;

        // AddItem 内部会再校验一次容量；失败则不扣钱
        if (!bag.AddItem(item)) return false;

        stock.Money -= price;
        return true;
    }
}
