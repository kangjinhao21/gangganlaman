using UnityEngine;
using UnityEngine.Events;

public class ShopController : MonoBehaviour
{
    int shopItemsNum = 3;
    public int ShopItemsNum { get { return shopItemsNum; } }

    public static ShopController Instance { get; set; }

    public event UnityAction<ShopItems> OnUpdateItemDes;
    public event UnityAction OnUpdateItemButton;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    public void UpdateItemDes(ShopItems items)
    {
        OnUpdateItemDes?.Invoke(items);
    }

    public void UpdateItemButton()
    {
        OnUpdateItemButton?.Invoke();
    }

    /// <summary>买一件物品：先校验余额与容量，再把物品放进背包，最后扣钱。</summary>
    public bool BuyItem(BackpackItemData item)
    {
        if (item == null || item.itemData == null) return false;

        var stock = StockController.Instance;
        var bag = BackpackController.Instance;
        if (stock == null || bag == null) return false;

        decimal price = (decimal)item.itemData.price;
        if (stock.Money < price) return false;

        // AddItem 内部会再校验一次容量；失败则不扣钱
        if (!bag.AddItem(item)) return false;

        stock.Money -= price;
        return true;
    }
}
