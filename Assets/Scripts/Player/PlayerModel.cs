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

    // 以下数值来自《游戏基础配置表》Sheet2。
    public const decimal DefaultStartingMoney = 1000m;
    public const decimal InitialDebt = 2000m;
    public const int DailyTimeSlots = 10;
    public const int maxWorkCount = 2;
    public const int DefaultCapacity = 64;

    decimal money = DefaultStartingMoney;
    Stock stock;
    int workCount = maxWorkCount;
    int backpackCapacity = DefaultCapacity;
    int usedCapacity = 0;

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
            OnBackpackChanged?.Invoke();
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

    // 保留原有单参数接口。
    public bool ItemSubtract(string itemName)
    {
        return ItemSubtract(itemName, false);
    }

    // 使用时优先消耗免费道具，出售时仅消耗可出售道具。
    public bool ItemSubtract(string itemName, bool paidOnly)
    {
        var item = GetItem(itemName);
        if (item == null || item.itemData == null || item.count <= 0 ||
            item.freeCount < 0 || item.freeCount > item.count || item.itemData.size < 0)
            return false;

        if (paidOnly && item.count <= item.freeCount)
            return false;

        if (!paidOnly && item.freeCount > 0)
            item.freeCount--;

        item.count--;
        int size = item.itemData.size;
        if (item.count == 0)
            backpack.Remove(item);

        usedCapacity = Mathf.Max(0, usedCapacity - size);
        OnBackpackChanged?.Invoke();
        return true;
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

    public void NotifyBackpackChanged()
    {
        OnBackpackChanged?.Invoke();
    }
}
