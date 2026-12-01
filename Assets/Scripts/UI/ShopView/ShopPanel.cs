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
        price.text = items.itemData.price.ToString("F2");
        buyButton.gameObject.SetActive(true);
    }

    /// <summary>刷新货架：保证格子数量，然后从物品列表里不重复地抽。</summary>
    public void Init()
    {
        var dic = ItemsDic.Instance;
        if (dic == null || dic.itemsList == null || dic.itemsList.Count == 0) return;

        int num = ShopController.Instance.ShopItemsNum;
        EnsureSlots(num);

        // 洗牌索引，保证三个格子不重复
        var indices = new List<int>();
        for (int i = 0; i < dic.itemsList.Count; i++) indices.Add(i);
        for (int i = indices.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            int tmp = indices[i];
            indices[i] = indices[j];
            indices[j] = tmp;
        }

        for (int i = 0; i < num; i++)
        {
            var data = dic.itemsList[indices[i % indices.Count]];
            ShopItemsList[i].itemData = data;
            ShopItemsList[i].UpdateSelf();
        }

        DefaultText();
        ShopController.Instance.UpdateItemButton();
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
            Debug.LogWarning("[Shop] 还没有选中商品（nowItem 为空）。");
            return;
        }

        // 背包物品是纯数据对象，直接 new；不再复制整个商店面板
        var toBuy = new BackpackItemData((ItemData)nowItem.itemData.Clone(), 1);

        if (!ShopController.Instance.BuyItem(toBuy)) return;

        nowItem.itemTexture.sprite = null;
        nowItem.itemData = null;
        DefaultText();
        ShopController.Instance.UpdateItemButton();
    }
}
