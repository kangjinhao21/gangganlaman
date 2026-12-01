using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class PlayerModel
{
    public event UnityAction<decimal> OnMoneyChanged;
    public event UnityAction<Stock> OnStockChanged;
    public event UnityAction OnWorkCountChanged;
    public event UnityAction OnBackpackCapacityChanged;
    public event UnityAction OnBackpackChanged;

    decimal money = 0;
    Stock stock;
    public const int maxWorkCount = 3;
    public const int DefaultCapacity = 64;
    int workCount = maxWorkCount;
    int backpackCapacity = DefaultCapacity;
    int usedCapacity = 0;

    // 只存纯数据，不再存 MonoBehaviour
    List<BackpackItemData> backpack = new List<BackpackItemData>();

    public int BackpackCapacity
    {
        get { return backpackCapacity; }
        set
        {
            if (backpackCapacity == value) return;
            backpackCapacity = value;
            OnBackpackCapacityChanged?.Invoke();
        }
    }

    public decimal Money
    {
        get { return money; }
        set
        {
            if (money == value) return;
            money = value;
            OnMoneyChanged?.Invoke(money);
        }
    }

    public int UsedCapacity
    {
        get { return usedCapacity; }
        set
        {
            if (usedCapacity == value) return;
            usedCapacity = value;
            OnBackpackChanged?.Invoke();      // 原来错发成了 OnMoneyChanged
        }
    }

    public Stock Stock
    {
        get { return stock; }
        set
        {
            stock = value;
            OnStockChanged?.Invoke(stock);
        }
    }

    public int WorkCount
    {
        get { return workCount; }
        set
        {
            workCount = value;
            OnWorkCountChanged?.Invoke();
        }
    }

    public BackpackItemData GetItem(int i)
    {
        if (i >= 0 && i < backpack.Count) return backpack[i];
        return null;
    }

    public BackpackItemData GetItem(string itemName)
    {
        for (int i = 0; i < backpack.Count; i++)
        {
            var item = backpack[i];
            if (item != null && item.itemData != null && item.itemData.itemName == itemName)
                return item;
        }
        return null;
    }

    /// <summary>数量减一；减到 0 就从背包移除，并回收占用的容量。</summary>
    public void ItemSubtract(string itemName)
    {
        var item = GetItem(itemName);
        if (item == null) return;

        if (item.count > 0) item.count--;

        if (item.itemData != null)
            UsedCapacity = Mathf.Max(0, UsedCapacity - item.itemData.size);

        if (item.count <= 0) backpack.Remove(item);
    }

    public List<BackpackItemData> Backpack
    {
        get { return backpack; }
        set
        {
            backpack = value ?? new List<BackpackItemData>();
            OnBackpackChanged?.Invoke();
        }
    }
}
