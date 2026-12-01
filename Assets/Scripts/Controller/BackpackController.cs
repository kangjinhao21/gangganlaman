using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>背包：物品的增删、容量校验、道具效果入口。</summary>
public class BackpackController : MonoBehaviour
{
    public event UnityAction<BackpackItems> OnClickItemButton;
    public event UnityAction OnBackpackCapacityChanged;

    public static BackpackController Instance { get; set; }

    [Header("测试参数（策划确认后替换）")]
    [SerializeField] private int itemTimeGain = 1;   // 时间类道具用掉后增加几格时间

    PlayerModel playerModel;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        playerModel = new PlayerModel();
    }

    public void InitPlayerModel(PlayerModel pm)
    {
        if (pm != null) playerModel = pm;
    }

    /// <summary>使用一件物品（参数是背包界面上的格子，用来取物品数据）。</summary>
    public bool UseItem(BackpackItems itemView)
    {
        if (itemView == null || itemView.itemData == null) return false;

        var data = itemView.itemData;
        if (!playerModel.ItemSubtract(data.itemName)) return false;

        ApplyItemEffect(data);
        return true;
    }

    /// <summary>道具效果。目前只实现了时间类，其余类型先记录日志。</summary>
    private void ApplyItemEffect(ItemData data)
    {
        if (!data.canUse) return;

        switch (data.ItemType)
        {
            case ItemType.Time:
                if (TimeController.Instance != null)
                    TimeController.Instance.GainTime(itemTimeGain);
                break;

            default:
                Debug.Log($"[Item] “{data.itemName}”({data.ItemType}) 的效果尚未实现。");
                break;
        }
    }

    /// <summary>把一件物品放进背包；背包满或数据非法返回 false。</summary>
    public bool AddItem(BackpackItemData item)
    {
        if (item == null || item.itemData == null) return false;

        int need = item.itemData.size * Mathf.Max(1, item.count);
        if (UsedCapacity + need > BackpackCapacity) return false;

        var exist = playerModel.GetItem(item.itemData.itemName);
        if (exist != null) exist.count += item.count;
        else playerModel.Backpack.Add(item);

        UsedCapacity += need;
        return true;
    }

    public BackpackItemData GetItemData(int i) => playerModel.GetItem(i);

    public void ClickItemButton(BackpackItems itemView) => OnClickItemButton?.Invoke(itemView);

    public List<BackpackItemData> Backpack
    {
        get => playerModel.Backpack;
        set => playerModel.Backpack = value;
    }

    public int BackpackCapacity
    {
        get => playerModel.BackpackCapacity;
        set
        {
            if (playerModel.BackpackCapacity == value) return;
            playerModel.BackpackCapacity = value;
            OnBackpackCapacityChanged?.Invoke();
        }
    }

    public int UsedCapacity
    {
        get => playerModel.UsedCapacity;
        set => playerModel.UsedCapacity = value;
    }
}
