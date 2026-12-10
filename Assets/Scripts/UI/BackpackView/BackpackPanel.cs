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

    [Tooltip("已创建出来的格子视图，只由本面板创建和使用")]
    public List<BackpackItems> itemButtonList = new List<BackpackItems>();

    [Tooltip("格子预制体（不是场景里的实例）")]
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
        // 出售按钮由 KurumiExtras 在面板打开时创建，这里保留空实现避免重复创建
    }

    public void OnSellItem()
    {
        if (nowItem == null)
        {
            SettlementToast.Notify("出售：先在背包里点选一件道具", false);
            return;
        }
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
        if (nowItem == null ||
            nowItem.itemData == null)
            return;

        bool isMark = BackpackController.IsMarkItem(
            nowItem.itemData.effect);

        bool ok = BackpackController.Instance.UseItem(nowItem);

        nowItem = null;

        UpdateSelf();
        DefaultItemDes();

        // 标记道具进入选择状态后关闭背包。
        if (ok && isMark)
        {
            pendingMessage = null;
            gameObject.SetActive(false);
            return;
        }

        // 保留原有普通道具反馈。
        if (!string.IsNullOrEmpty(pendingMessage))
        {
            ItemDescription.text = pendingMessage;
            pendingMessage = null;
        }
        else if (!ok)
        {
            ItemDescription.text = "这个道具现在用不了";
        }
    }

    /// <summary>丢弃当前选中的道具，返还 0 元。也给按钮的 OnClick 直接挂。</summary>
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

    /// <summary>按数据全量刷新：数量不够就补格子，多余的隐藏。</summary>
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

        Capacity.text = "容量  " + BackpackController.Instance.UsedCapacity
                       + " / " + BackpackController.Instance.BackpackCapacity;
    }

    /// <summary>只负责保证格子视图数量够用，不碰内容。</summary>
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

    /// <summary>道具使用结果（鉴别结论 / 行情报告）显示在详情栏。</summary>
    void ShowItemMessage(string message)
    {
        if (string.IsNullOrEmpty(message)) return;

        pendingMessage = message;
        if (ItemDescription != null) ItemDescription.text = message;
    }
}
