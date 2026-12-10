using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BackpackPanel : MonoBehaviour
{
    public GameObject view;
    public TMP_Text ItemDescription;
    public TMP_Text ItemName;
    public TMP_Text Capacity;
    public Button Close;
    public Button UseItem;
    public Button DiscardItem;

    [Tooltip("宸插垱寤哄嚭鏉ョ殑鏍煎瓙瑙嗗浘锛屽彧鐢辨湰闈㈡澘鍒涘缓鍜屼娇鐢�")]
    public List<BackpackItems> itemButtonList = new List<BackpackItems>();

    [Tooltip("鏍煎瓙棰勫埗浣擄紙涓嶆槸鍦烘櫙閲岀殑瀹炰緥锛�")]
    public BackpackItems itemButton;

    public BackpackItems nowItem;

    private string pendingMessage;

    void Start()
    {
        DefaultItemDes();
        Close.onClick.AddListener(Onclose);
        UseItem.onClick.AddListener(OnUseItem);
        if (DiscardItem != null) DiscardItem.onClick.AddListener(OnDiscardItem);
        BackpackController.Instance.OnClickItemButton += UpdateItemDescribe;
        BackpackController.Instance.OnItemMessage += ShowItemMessage;
        UpdateSelf();
        CreateSellButton();
    }

    void CreateSellButton()
    {
        if (DiscardItem == null) return;

        var clone = Instantiate(DiscardItem.gameObject, DiscardItem.transform.parent);
        clone.name = "出售道具按钮";
        var rt = (RectTransform)clone.transform;
        rt.anchoredPosition = ((RectTransform)DiscardItem.transform).anchoredPosition + new Vector2(0f, -78f);

        var btn = clone.GetComponent<Button>();
        btn.onClick.RemoveAllListeners();
        btn.onClick.AddListener(OnSellItem);
        btn.gameObject.SetActive(true);

        var label = clone.GetComponentInChildren<TMP_Text>();
        if (label != null) label.text = "出售道具";
    }

    public void OnSellItem()
    {
        if (nowItem == null) return;
        BackpackController.Instance.SellItem(nowItem);
        nowItem = null;
        DefaultItemDes();
        UpdateSelf();
    }

    void OnDestroy()
    {
        if (BackpackController.Instance != null)
        {
            BackpackController.Instance.OnClickItemButton -= UpdateItemDescribe;
            BackpackController.Instance.OnItemMessage -= ShowItemMessage;
        }
    }

    void Onclose()
    {
        gameObject.SetActive(false);
    }

    void OnUseItem()
    {
        if (nowItem == null) return;
        bool ok = BackpackController.Instance.UseItem(nowItem);
        nowItem = null;
        UpdateSelf();
        DefaultItemDes();

        // 浣跨敤缁撴灉锛堥壌鍒粨璁� / 琛屾儏鎶ュ憡锛夎鐩栦綇榛樿鎻忚堪
        if (!string.IsNullOrEmpty(pendingMessage))
        {
            ItemDescription.text = pendingMessage;
            pendingMessage = null;
        }
        else if (!ok)
        {
            ItemDescription.text = "杩欎釜閬撳叿鐜板湪鐢ㄤ笉浜�";
        }
    }

    /// <summary>涓㈠純褰撳墠閫変腑鐨勯亾鍏凤紝杩旇繕 0 鍏冦�備篃缁欐寜閽殑 OnClick 鐩存帴鎸傘��</summary>
    public void OnDiscardItem()
    {
        if (nowItem == null) return;
        BackpackController.Instance.DiscardItem(nowItem);
        nowItem = null;
        DefaultItemDes();
        UpdateSelf();
    }

    void DefaultItemDes()
    {
        ItemDescription.text = "";
        ItemName.text = "";
        UseItem.gameObject.SetActive(false);
        if (DiscardItem != null) DiscardItem.gameObject.SetActive(false);
    }

    /// <summary>鎸夋暟鎹叏閲忓埛鏂帮細鏁伴噺涓嶅灏辫ˉ鏍煎瓙锛屽浣欑殑闅愯棌銆�</summary>
    public void UpdateSelf()
    {
        DefaultItemDes();

        var bag = BackpackController.Instance.Backpack;
        EnsureViewCount(bag.Count);

        for (int i = 0; i < itemButtonList.Count; i++)
        {
            var view = itemButtonList[i];
            bool hasData = i < bag.Count && bag[i] != null && bag[i].itemData != null;

            if (view.gameObject.activeSelf != hasData)
                view.gameObject.SetActive(hasData);

            if (!hasData) continue;

            view.itemData = bag[i].itemData;
            view.count = bag[i].count;
            view.UpdateSelf();
        }

        Capacity.text = "瀹归噺  " + BackpackController.Instance.UsedCapacity
                       + " / " + BackpackController.Instance.BackpackCapacity;
    }

    /// <summary>鍙礋璐ｄ繚璇佹牸瀛愯鍥炬暟閲忓鐢紝涓嶇鍐呭銆�</summary>
    void EnsureViewCount(int need)
    {
        while (itemButtonList.Count < need)
        {
            var v = Instantiate(itemButton, view.transform);
            itemButtonList.Add(v);
        }
    }

    void UpdateItemDescribe(BackpackItems itemView)
    {
        if (itemView == null || itemView.itemData == null) return;

        ItemDescription.text = itemView.itemData.text;
        ItemName.text = itemView.itemData.itemName;
        UseItem.gameObject.SetActive(itemView.itemData.canUse);
        if (DiscardItem != null) DiscardItem.gameObject.SetActive(true);
        nowItem = itemView;
    }

    /// <summary>閬撳叿浣跨敤缁撴灉锛堥壌鍒粨璁� / 琛屾儏鎶ュ憡锛夋樉绀哄湪璇︽儏鏍忋��</summary>
    void ShowItemMessage(string message)
    {
        if (string.IsNullOrEmpty(message)) return;

        pendingMessage = message;
        if (ItemDescription != null) ItemDescription.text = message;
    }
}
