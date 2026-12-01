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

    /// <summary>道具效果。按 ItemData.effect 分发；effect 还是 Auto 时回退到 ItemType 的旧逻辑。</summary>
    private void ApplyItemEffect(ItemData data)
    {
        if (!data.canUse)
        {
            Debug.Log($"[Item] “{data.itemName}” 是持有型道具，不能主动使用。");
            return;
        }

        var effect = data.effect;
        if (effect == ItemEffect.Auto)
        {
            // 兼容老资产：时间类走加时间，其余先记日志
            effect = data.ItemType == ItemType.Time ? ItemEffect.GainTime : ItemEffect.Auto;
        }

        switch (effect)
        {
            case ItemEffect.GainTime:
                if (TimeController.Instance != null)
                {
                    TimeController.Instance.GainTime(itemTimeGain);
                    Debug.Log($"[Item] 使用“{data.itemName}”，时间 +{itemTimeGain} 格。");
                }
                break;

            case ItemEffect.Insurance:
            case ItemEffect.Leverage:
            case ItemEffect.StopLoss:
                if (InvestmentItemResolver.Instance == null)
                {
                    Debug.LogWarning("[Item] 场景里缺少 InvestmentItemResolver，投资类道具无法生效。");
                    break;
                }
                if (InvestmentItemResolver.Instance.Activate(data))
                    Debug.Log($"[Item] 使用“{data.itemName}”，下一次翻牌生效。");
                break;

            case ItemEffect.ReduceInfoCost:
            case ItemEffect.ReduceMailWait:
            case ItemEffect.RaiseAccuracy:
            case ItemEffect.InfoDiscount:
                // 这几种要改 A 侧信息渠道的耗时 / 准确率，等 A 提供
                // CanActivateInfoDiscount(itemId) / TryActivateInfoDiscount(itemId) 之后接进来。
                Debug.LogWarning($"[Item] “{data.itemName}” 需要 A 侧信息渠道接口，暂未生效。");
                break;

            default:
                Debug.LogWarning($"[Item] “{data.itemName}”({data.ItemType}) 没有配置 effect，效果未实现。");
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
