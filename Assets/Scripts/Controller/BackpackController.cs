using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class BackpackController : MonoBehaviour
{
    public event UnityAction<BackpackItems> OnClickItemButton;
    public event UnityAction OnBackpackCapacityChanged;

    public static BackpackController Instance { get; set; }

    PlayerModel playerModel;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    public void InitPlayerModel(PlayerModel pm)
    {
        playerModel = pm;
    }

    /// <summary>使用一件物品（参数是背包界面上的那个格子，用来取物品名）。</summary>
    public bool UseItem(BackpackItems itemView)
    {
        if (itemView == null || itemView.itemData == null) return false;
        playerModel.ItemSubtract(itemView.itemData.itemName);
        return true;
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

    public BackpackItemData GetItemData(int i)
    {
        return playerModel.GetItem(i);
    }

    public void ClickItemButton(BackpackItems itemView)
    {
        OnClickItemButton?.Invoke(itemView);
    }

    public List<BackpackItemData> Backpack
    {
        get { return playerModel.Backpack; }
        set { playerModel.Backpack = value; }
    }

    public int BackpackCapacity
    {
        get { return playerModel.BackpackCapacity; }
        set
        {
            if (playerModel.BackpackCapacity == value) return;
            playerModel.BackpackCapacity = value;
            OnBackpackCapacityChanged?.Invoke();
        }
    }

    public int UsedCapacity
    {
        get { return playerModel.UsedCapacity; }
        set { playerModel.UsedCapacity = value; }
    }
}
