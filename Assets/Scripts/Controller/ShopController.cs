using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// 商店：每日刷新货架、校验解锁天数 / 余额 / 容量、扣款入库。
/// 规则来源《道具与商店表》商店配置：每日上架 3 件、每种库存 1、至少 1 件信息类、
/// 当日售罄不补、不同天可重复上架、不支持手动刷新。
/// </summary>
public class ShopController : MonoBehaviour
{
    [SerializeField] private int shopItemsNum = 3;
    [Tooltip("每天至少上架几件信息类道具")]
    [SerializeField] private int guaranteedInfoPerDay = 1;
    [Tooltip("勾上后，未到解锁天数的道具买不了 / 刷不出来")]
    [SerializeField] private bool enforceUnlockDay = true;
    [Tooltip("当日不重复上架同一种道具")]
    [SerializeField] private bool uniquePerDay = true;

    public int ShopItemsNum => shopItemsNum;
    public static ShopController Instance { get; set; }

    public event UnityAction<ShopItems> OnUpdateItemDes;
    public event UnityAction OnUpdateItemButton;
    public event UnityAction OnShopRefreshed;

    readonly List<ItemData> todayStock = new List<ItemData>();
    int stockedDay = -1;
    bool subscribed;

    /// <summary>今天货架上的商品（买掉会从这里移除）。</summary>
    public IReadOnlyList<ItemData> TodayStock => todayStock;

    /// <summary>当前是第几天；场景里没有 GameBridge 时按第 1 天算。</summary>
    public static int CurrentDay()
    {
        var bridge = Object.FindAnyObjectByType<Kurumi.Integration.GameBridge>();
        return bridge != null ? bridge.CurrentDay : 1;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void Update()
    {
        // TimeController 的 Awake 顺序不保证，这里做一次延迟订阅
        if (subscribed || TimeController.Instance == null) return;
        TimeController.Instance.DayStarted += HandleNewDay;
        subscribed = true;
    }

    private void OnDestroy()
    {
        if (subscribed && TimeController.Instance != null)
            TimeController.Instance.DayStarted -= HandleNewDay;
    }

    // TimeController.DayStarted 触发时，GameBridge 的天数不一定已经推进（两者没有先后约定），
    // 这里直接 RefreshForDay(CurrentDay()) 会拿到昨天的天数，日志和货架都会慢一天。
    // 改成只把货架标记为"过期"，真正刷新交给下一次访问 EnsureTodayStock。
    private void HandleNewDay()
    {
        stockedDay = -1;
        OnShopRefreshed?.Invoke();
    }

    public void UpdateItemDes(ShopItems items) => OnUpdateItemDes?.Invoke(items);
    public void UpdateItemButton() => OnUpdateItemButton?.Invoke();

    /// <summary>今天还没刷过就刷一次；每天开头自动刷新。</summary>
    public void EnsureTodayStock()
    {
        int day = CurrentDay();
        if (Kurumi.Core.AllModeEffects.ShopRefreshOnEntryToday) { RefreshForDay(day); return; }
        if (stockedDay != day) RefreshForDay(day);
    }

    /// <summary>按天数重建货架。</summary>
    public void RefreshForDay(int day)
    {
        if (refreshDay != day) { refreshDay = day; refreshCount = 0; }

        if (day < 1) day = 1;
        stockedDay = day;
        todayStock.Clear();

        var dic = ItemsDic.Instance;
        if (dic == null || dic.itemsList == null || dic.itemsList.Count == 0)
        {
            OnShopRefreshed?.Invoke();
            return;
        }

        var pool = new List<ItemData>();
        for (int i = 0; i < dic.itemsList.Count; i++)
        {
            var item = dic.itemsList[i];
            if (item == null) continue;
            // shopWeight <= 0 的道具不上架（测试道具 Test/Timely 用它排除，别让策划表里的权重被测试数据稀释）
            if (item.shopWeight <= 0) continue;
            // ALL IN 专属道具只在 ALL IN 模式上架
            if (item.allModeOnly && !Kurumi.Core.GameMode.IsAllIn) continue;
            if (Kurumi.Economy.CreditEconomy.IsCreditItem(item.effect) &&
    !Kurumi.Economy.CreditEconomy.Enabled)
                continue;
            if (enforceUnlockDay && !item.IsUnlocked(day)) continue;
            pool.Add(item);
        }

        // 1) 保底：至少 guaranteedInfoPerDay 件信息类
        int shelf = shopItemsNum;
        if (Kurumi.Core.GameMode.IsAllIn)
        {
            shelf = Mathf.Max(shelf, 4) + Kurumi.Core.AllModeEffects.ShopBonus;
            var mustAll = PickWeighted(pool, item => item.allModeOnly);
            if (mustAll != null)
            {
                todayStock.Add(mustAll);
                pool.Remove(mustAll);
            }
        }

        int infoPicked = 0;
        for (int i = 0; i < guaranteedInfoPerDay; i++)
        {
            var info = PickWeighted(pool, item => item.ItemType == ItemType.Information);
            if (info == null) break;
            todayStock.Add(info);
            if (uniquePerDay) pool.Remove(info);
            infoPicked++;
        }

        // 2) 其余按上架权重随机补齐
        while (todayStock.Count < shelf && pool.Count > 0)
        {
            var picked = PickWeighted(pool, null);
            if (picked == null) break;
            todayStock.Add(picked);
            if (uniquePerDay) pool.Remove(picked);
            else pool.Remove(picked);   // 池子用尽即停，避免死循环
        }

        Debug.Log($"[Shop] 第 {day} 天刷新货架：{string.Join("、", todayStock.ConvertAll(x => x.itemName))}");
        OnShopRefreshed?.Invoke();
    }

    static ItemData PickWeighted(List<ItemData> pool, System.Predicate<ItemData> filter)
    {
        int total = 0;
        for (int i = 0; i < pool.Count; i++)
        {
            if (filter != null && !filter(pool[i])) continue;
            total += Mathf.Max(1, pool[i].shopWeight);
        }
        if (total <= 0) return null;

        int roll = Random.Range(0, total);
        for (int i = 0; i < pool.Count; i++)
        {
            if (filter != null && !filter(pool[i])) continue;
            roll -= Mathf.Max(1, pool[i].shopWeight);
            if (roll < 0) return pool[i];
        }
        return null;
    }

    /// <summary>某个商品被买走了（库存 1，直接下架）。</summary>
    int refreshCount;
    int refreshDay = -1;

    /// <summary>本次刷新要花的信用点：2 → 3 → 5 → 8 → 12 …（增量 1、2、3、4 …）</summary>
    public int RefreshCost => 2 + refreshCount * (refreshCount + 1) / 2;

    /// <summary>花信用点重刷今日货架。每天第一次 2 点，之后逐次变贵。</summary>
    public bool TryRefreshWithCredit()
    {
        if (!Kurumi.Economy.CreditEconomy.Enabled)
        {
            SettlementToast.Notify("刷新：只有信用点商店才支持刷新");
            return false;
        }

        int cost = RefreshCost;
        if (Kurumi.Economy.CreditEconomy.Credits < cost)
        {
            SettlementToast.Notify($"刷新：信用点不够，需要 {cost} 点", false);
            return false;
        }

        Kurumi.Economy.CreditEconomy.TrySpend(cost);
        refreshCount++;
        RefreshForDay(CurrentDay());
        SettlementToast.Notify($"刷新：货架已刷新，下次需要 {RefreshCost} 信用点");
        return true;
    }

    public void MarkSold(ItemData item)
    {
        if (item != null) todayStock.Remove(item);
    }

    /// <summary>当前事件下的实际售价：王之财宝免费、瓦尔普吉斯之夜半价。</summary>
    public static decimal ShopPrice(ItemData data)
    {
        if (data == null) return 0m;
        decimal price = (decimal)data.price;

        // ALL 长周期模式：商品定价压到原价 1%，最低 1 信用点
        if (Kurumi.Economy.CreditEconomy.Enabled)
            price = Mathf.Max(1, Mathf.RoundToInt((float)price * 0.01f));

        if (Kurumi.Core.AllModeEffects.ShopFreeToday) return 0m;
        if (Kurumi.Core.AllModeEffects.ShopHalfToday) return decimal.Round(price * 0.5m, 2);
        return price;
    }

    /// <summary>买一件物品：校验解锁天数、余额与容量 → 入库 → 扣钱。</summary>
    public bool BuyItem(BackpackItemData item)
    {
        if (item == null || item.itemData == null)
        {
            Debug.LogWarning("[Shop] 物品数据为空，无法购买。");
            return false;
        }
        if (Kurumi.Integration.GameBridge.DayLocked)
        {
            Debug.LogWarning("[Shop] 当天已结算，进入次日之前不能购买。");
            return false;
        }

        var stock = StockController.Instance;
        var bag = BackpackController.Instance;
        if (stock == null || bag == null)
        {
            Debug.LogWarning($"[Shop] 缺少依赖：StockController={stock != null}, BackpackController={bag != null}");
            return false;
        }

        if (enforceUnlockDay && !item.itemData.IsUnlocked(CurrentDay()))
        {
            Debug.LogWarning($"[Shop] 还没解锁：{item.itemData.itemName} 需要第 {item.itemData.unlockDay} 天，当前第 {CurrentDay()} 天。");
            return false;
        }

        decimal price = ShopPrice(item.itemData);
        bool useCredits = Kurumi.Economy.CreditEconomy.Enabled;

        if (price < 0m)
        {
            Debug.LogWarning($"[Shop] 价格异常：{price}");
            return false;
        }

        if (useCredits)
        {
            if (Kurumi.Economy.CreditEconomy.Credits < price)
            {
                Debug.LogWarning($"[Shop] 信用点不足：持有={Kurumi.Economy.CreditEconomy.Credits}，价格={price}");
                SettlementToast.Notify($"信用点不够：需要 {price} 点，你只有 {Kurumi.Economy.CreditEconomy.Credits} 点", false);
                return false;
            }
        }
        else if (stock.Money < price)
        {
            Debug.LogWarning($"[Shop] 余额不足：现金={stock.Money}，价格={price}");
            SettlementToast.Notify($"钱不够：这件要 {price:F2}，你只有 {stock.Money:F2}", false);
            return false;
        }

        // AddItem 内部会再校验一次容量；失败则不扣钱
        if (!bag.AddItem(item))
        {
            Debug.LogWarning($"[Shop] 背包放不下：已用={bag.UsedCapacity}，容量={bag.BackpackCapacity}，物品体积={item.itemData.size}");
            if (bag.IsSlotFull)
                SettlementToast.Notify($"背包道具栏已满（{bag.MaxItemSlots} 格），先丢一件再来买", false);
            else
                SettlementToast.Notify($"背包容量不够：这件要占 {item.itemData.size} 格，剩余 {bag.BackpackCapacity - bag.UsedCapacity} 格", false);
            return false;
        }

        if (useCredits)
        {
            Kurumi.Economy.CreditEconomy.TrySpend(Mathf.RoundToInt((float)price));
            Debug.Log($"[Shop] 购买成功（信用点）：{item.itemData.itemName}，花费 {price}，余额 {Kurumi.Economy.CreditEconomy.Credits}");
        }
        else
        {
            stock.Money -= price;
            Debug.Log($"[Shop] 购买成功：{item.itemData.itemName}，花费 {price}，余额 {stock.Money}");
        }
        return true;
    }
}
