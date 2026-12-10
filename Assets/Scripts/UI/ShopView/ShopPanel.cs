using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ShopPanel : MonoBehaviour
{
    public Button closeButton;
    public Button buyButton;
    public TMP_Text itemDescribe;
    public TMP_Text itemName;
    public TMP_Text money;
    public TMP_Text price;
    public ShopItems itemButton;
    public Transform view;
    public List<ShopItems> ShopItemsList = new List<ShopItems>();
    public ShopItems nowItem = null;

    void Start()
    {
        closeButton.onClick.AddListener(Close);
        buyButton.onClick.AddListener(Buy);

        if (ShopController.Instance != null)
            ShopController.Instance.OnUpdateItemDes += UpdateItemDes;
        if (StockController.Instance != null)
            StockController.Instance.OnMoneyChanged += UpdateSelf;

        DefaultText();
    }


    void OnRefresh()
    {
        if (ShopController.Instance == null) return;
        if (ShopController.Instance.TryRefreshWithCredit()) Init();
    }

    void OnDestroy()
    {
        if (ShopController.Instance != null)
            ShopController.Instance.OnUpdateItemDes -= UpdateItemDes;
        if (StockController.Instance != null)
            StockController.Instance.OnMoneyChanged -= UpdateSelf;
    }

    void DefaultText()
    {
        itemDescribe.text = "";
        itemName.text = "";
        price.text = "";
        buyButton.gameObject.SetActive(false);
        nowItem = null;
    }

    public void UpdateItemDes(ShopItems items)
    {
        if (items == null || items.itemData == null) return;

        nowItem = items;
        itemDescribe.text = items.itemData.text;
        itemName.text = items.itemData.itemName;
        price.text = ShopController.ShopPrice(items.itemData).ToString("F2");
        buyButton.gameObject.SetActive(true);
    }

    /// <summary>把控制器算好的当日货架渲染到格子上�????</summary>
    public void Init()
    {
        var shop = ShopController.Instance;
        if (shop == null) return;

        shop.EnsureTodayStock();
        var stock = shop.TodayStock;

        EnsureSlots(Mathf.Max(1, stock.Count));

        for (int i = 0; i < ShopItemsList.Count; i++)
        {
            bool hasItem = i < stock.Count;
            ShopItemsList[i].itemData = hasItem ? stock[i] : null;
            ShopItemsList[i].UpdateSelf();
        }

        DefaultText();
        shop.UpdateItemButton();
    }

    void EnsureSlots(int num)
    {
        while (ShopItemsList.Count < num)
        {
            var slot = Instantiate(itemButton, view);
            ShopItemsList.Add(slot);
        }
    }

    public void UpdateSelf(decimal _ = 0)
    {
        if (Kurumi.Economy.CreditEconomy.Enabled)
            money.text = "信用�??  " + Kurumi.Economy.CreditEconomy.Credits;
        else
            money.text = "余额  ¥ " + StockController.Instance.Money.ToString("F2");
    }

    void Close()
    {
        gameObject.SetActive(false);
    }

    void Buy()
    {
        if (nowItem == null || nowItem.itemData == null)
        {
            Debug.LogWarning("[Shop] 还没有�??�中商品（nowItem 为空）�????");
            return;
        }

        // 背包物品是纯数据对象，直�?? new；不再复制整个商店面�??
        var source = nowItem.itemData;
        var toBuy = new BackpackItemData((ItemData)source.Clone(), 1);

        if (!ShopController.Instance.BuyItem(toBuy)) return;

        // 库存只有 1 件：买走就从当日货架下架
        ShopController.Instance.MarkSold(source);

        nowItem.itemTexture.sprite = null;
        nowItem.itemData = null;
        DefaultText();
        ShopController.Instance.UpdateItemButton();
    }
}
