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

    // 刷新商品按钮（场景中已有 OnClick 绑定）。
    public void OnRefreshProducts()
    {
        if (ShopController.Instance == null) return;
        if (ShopController.Instance.TryRefreshWithCredit())
            RenderStock(false);
    }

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
        OnRefreshProducts();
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
        decimal currentPrice = ShopController.ShopPrice(items.itemData);
        price.text = Kurumi.Economy.CreditEconomy.Enabled
            ? currentPrice.ToString("0") : currentPrice.ToString("F2");
        buyButton.gameObject.SetActive(true);
    }

    public void Init()
    {
        RenderStock(true);
    }

    private void RenderStock(bool refreshOnEntry)
    {
        var shop = ShopController.Instance;
        if (shop == null) return;

        shop.EnsureTodayStock(refreshOnEntry);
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
        UpdateSelf();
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
            money.text = "信用点  " + Kurumi.Economy.CreditEconomy.Credits;
        else if (StockController.Instance != null)
            money.text = "现金 ： " + StockController.Instance.Money.ToString("F2");
    }

    void Update()
    {
        if (!Kurumi.Economy.CreditEconomy.Enabled || money == null) return;
        string text = "信用点  " + Kurumi.Economy.CreditEconomy.Credits;
        if (money.text != text) money.text = text;
    }

    void Close()
    {
        gameObject.SetActive(false);
    }

    void Buy()
    {
        if (nowItem == null || nowItem.itemData == null || ShopController.Instance == null)
        {
            Debug.LogWarning("[Shop] 还没有选中商品。");
            return;
        }

        var source = nowItem.itemData;
        var toBuy = new BackpackItemData((ItemData)source.Clone(), 1);
        if (!ShopController.Instance.BuyItem(toBuy)) return;

        // BuyItem 已扣款、入库并下架；这里只更新界面。
        nowItem.itemTexture.sprite = null;
        nowItem.itemData = null;
        DefaultText();
        ShopController.Instance.UpdateItemButton();
        UpdateSelf();
    }
}
