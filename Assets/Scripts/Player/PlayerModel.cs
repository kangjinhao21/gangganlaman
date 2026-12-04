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

    // 以下数值来自《游戏基础配置表》Sheet2
    public const decimal DefaultStartingMoney = 1000m;   // 初始现金
    public const decimal InitialDebt = 2000m;            // 初始负债
    public const int DailyTimeSlots = 10;                // 每日总时间格
    public const int maxWorkCount = 2;                   // 每日打工上限
    public const int DefaultCapacity = 64;               // 背包容量（道具栏槽位另由 BackpackController.maxItemSlots 控制）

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

    /// <summary>数量减一；减到 0 就从背包移除并回收容量。找不到返回 false。</summary>
    public bool ItemSubtract(string itemName)
    {
        var item = GetItem(itemName);
        if (item == null) return false;

        if (item.count > 0) item.count--;

        if (item.itemData != null)
            UsedCapacity = Mathf.Max(0, UsedCapacity - item.itemData.size);

        if (item.count <= 0) backpack.Remove(item);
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

    /// <summary>外部直接改了 backpack 列表内容（例如读档）后，手动通知界面刷新。</summary>
    public void NotifyBackpackChanged()
    {
        OnBackpackChanged?.Invoke();
    }
}
