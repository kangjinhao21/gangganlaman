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
        CreateRefreshButton();
    }

    void CreateRefreshButton()
    {
        if (buyButton == null) return;

        var clone = Instantiate(buyButton.gameObject, buyButton.transform.parent);
        clone.name = "刷新商品按钮";
        var rt = (RectTransform)clone.transform;
        rt.anchoredPosition = ((RectTransform)buyButton.transform).anchoredPosition + new Vector2(-210f, 0f);

        var btn = clone.GetComponent<Button>();
        btn.onClick.RemoveAllListeners();
        btn.onClick.AddListener(OnRefresh);
        btn.gameObject.SetActive(true);

        var label = clone.GetComponentInChildren<TMP_Text>();
        if (label != null) label.text = "刷新商品";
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

    /// <summary>鎶婃帶鍒跺櫒绠楀ソ鐨勫綋鏃ヨ揣鏋舵覆鏌撳埌鏍煎瓙涓娿��</summary>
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
            money.text = "淇＄敤鐐�  " + Kurumi.Economy.CreditEconomy.Credits;
        else
            money.text = "浣欓  楼 " + StockController.Instance.Money.ToString("F2");
    }

    void Close()
    {
        gameObject.SetActive(false);
    }

    void Buy()
    {
        if (nowItem == null || nowItem.itemData == null)
        {
            Debug.LogWarning("[Shop] 杩樻病鏈夐�変腑鍟嗗搧锛坣owItem 涓虹┖锛夈��");
            return;
        }

        // 鑳屽寘鐗╁搧鏄函鏁版嵁瀵硅薄锛岀洿鎺� new锛涗笉鍐嶅鍒舵暣涓晢搴楅潰鏉�
        var source = nowItem.itemData;
        var toBuy = new BackpackItemData((ItemData)source.Clone(), 1);

        if (!ShopController.Instance.BuyItem(toBuy)) return;

        // 搴撳瓨鍙湁 1 浠讹細涔拌蛋灏变粠褰撴棩璐ф灦涓嬫灦
        ShopController.Instance.MarkSold(source);

        nowItem.itemTexture.sprite = null;
        nowItem.itemData = null;
        DefaultText();
        ShopController.Instance.UpdateItemButton();
    }
}
