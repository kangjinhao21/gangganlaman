using System;
using System.Collections.Generic;
using UnityEngine;

public partial class ShopController
{
    [Serializable]
    public class State
    {
        public int stockedDay = -1;
        public int refreshDay = -1;
        public int refreshCount;
        public List<string> stock = new List<string>();
    }

    public string CaptureShopState(int day)
    {
        var state = new State();
        if (stockedDay == day)
        {
            state.stockedDay = stockedDay;
            state.refreshDay = refreshDay;
            state.refreshCount = refreshCount;
            foreach (var item in todayStock)
            {
                if (item != null) state.stock.Add(item.itemName);
            }
        }
        return JsonUtility.ToJson(state);
    }

    private static bool TryReadShopState(string json, int day, out State state)
    {
        state = null;
        // 旧 v9 没有商店状态，首次进入商店时重新生成。
        if (string.IsNullOrEmpty(json))
        {
            state = new State();
            return true;
        }
        try
        {
            state = JsonUtility.FromJson<State>(json);
            if (state == null || state.stock == null || state.refreshCount < 0)
                return false;
            if (state.stockedDay == -1)
                return state.refreshDay == -1 && state.refreshCount == 0 && state.stock.Count == 0;
            if (state.stockedDay != day || state.refreshDay != day)
                return false;
            foreach (string name in state.stock)
                if (string.IsNullOrWhiteSpace(name)) return false;
            return true;
        }
        catch { return false; }
    }

    public static bool ValidateShopState(string json, int day)
    {
        return TryReadShopState(json, day, out _);
    }

    public bool TryRestoreShopState(string json, int day)
    {
        if (!TryReadShopState(json, day, out State state))
            return false;

        var restored = new List<ItemData>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (string name in state.stock)
        {
            var item = ItemsDic.Instance != null ? ItemsDic.Instance.GetItemByName(name) : null;
            if (item == null || name == "邮件加急券") return false;
            if (uniquePerDay && !names.Add(name)) return false;
            if (item.allModeOnly && !Kurumi.Core.GameMode.IsAllIn) return false;
            if (Kurumi.Economy.CreditEconomy.IsCreditItem(item.effect) &&
                !Kurumi.Economy.CreditEconomy.Enabled) return false;
            if (enforceUnlockDay && !item.IsUnlocked(day)) return false;
            restored.Add(item);
        }

        // 整批校验后再应用，异常由总存档事务回滚。
        todayStock.Clear();
        todayStock.AddRange(restored);
        stockedDay = state.stockedDay;
        refreshDay = state.refreshDay;
        refreshCount = state.refreshCount;
        return true;
    }
}
