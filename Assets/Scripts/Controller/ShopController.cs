using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// 商店：每日刷新货架、校验解锁天数 / 余额 / 容量、扣款入库。
/// 规则来源《道具与商店表》商店配置：每日上架 3 件、每种库存 1、至少 1 件信息类、
/// 当日库存有限；信用点商店支持付费刷新，特殊事件可改变价格与刷新规则。
/// </summary>
public partial class ShopController : MonoBehaviour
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
        if (Instance == this) Instance = null;
    }

    // TimeController.DayStarted 触发时，GameBridge 的天数不一定已经推进（两者没有先后约定），
    // 这里直接 RefreshForDay(CurrentDay()) 会拿到昨天的天数，日志和货架都会慢一天。
    // 改成只把货架标记为"过期"，真正刷新交给下一次访问 EnsureTodayStock。
    private void HandleNewDay()
    {
        stockedDay = -1;
        refreshDay = -1;
        refreshCount = 0;
        todayStock.Clear();
        OnShopRefreshed?.Invoke();
    }

    public void UpdateItemDes(ShopItems items) => OnUpdateItemDes?.Invoke(items);
    public void UpdateItemButton() => OnUpdateItemButton?.Invoke();

    /// <summary>今天还没刷过就刷一次；每天开头自动刷新。</summary>
    public void EnsureTodayStock(
        bool refreshOnEntry = true)
    {
        int day = CurrentDay();

        if (stockedDay != day ||
            (refreshOnEntry &&
            Kurumi.Core.AllModeEffects.ShopRefreshOnEntryToday))
        {
            RefreshForDay(day);
        }
    }

    /// <summary>按天数重建货架。</summary>
    public void RefreshForDay(int day)
    {
        if (day < 1) day = 1;
        if (refreshDay != day) { refreshDay = day; refreshCount = 0; }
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
            if (item == null || item.itemName == "邮件加急券") continue;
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
    public int RefreshCost
    {
        get
        {
            long count = refreshDay == CurrentDay() ? refreshCount : 0;
            long cost = 2L + count * (count + 1L) / 2L;
            return (int)System.Math.Min(cost, int.MaxValue);
        }
    }

    /// <summary>花信用点重刷今日货架。每天第一次 2 点，之后逐次变贵。</summary>
    public bool TryRefreshWithCredit()
    {
        if (!Kurumi.Economy.CreditEconomy.Enabled)
        {
            SettlementToast.Notify("当前模式不支持信用点刷新", false);
            return false;
        }
        var gate = FindAnyObjectByType<AInteractionGate>();
        if (gate == null || !gate.CanAct || Kurumi.Integration.GameBridge.DayLocked)
            return false;

        int day = CurrentDay();
        int cost = RefreshCost;
        if (refreshDay == day && refreshCount == int.MaxValue) return false;
        if (!Kurumi.Economy.CreditEconomy.TrySpend(cost))
        {
            SettlementToast.Notify($"信用点不足，刷新需要 {cost} 点", false);
            return false;
        }
        if (refreshDay != day)
        {
            refreshDay = day;
            refreshCount = 0;
        }
        refreshCount++;
        RefreshForDay(day);
        SettlementToast.Notify($"刷新成功，下次需要 {RefreshCost} 信用点", true);
        return true;
    }

    public void MarkSold(ItemData item)
    {
        if (item != null) todayStock.Remove(item);
    }

    /// <summary>当前事件下的实际售价：王之财宝免费、瓦尔普吉斯之夜半价。</summary>
    public static decimal ShopPrice(ItemData data)
    {
        if (data == null)
            return 0m;

        decimal price = (decimal)data.price;

        bool useCredits =
            Kurumi.Economy.CreditEconomy.Enabled;

        if (useCredits)
        {
            price = Mathf.Max(
                1,
                Mathf.RoundToInt(data.price * 0.01f));
        }

        // 王之财宝：免费购买。
        if (Kurumi.Core.AllModeEffects.ShopFreeToday)
            return 0m;

        // 瓦尔普吉斯之夜：半价购买。
        if (Kurumi.Core.AllModeEffects.ShopHalfToday)
        {
            price *= 0.5m;

            // 信用点不允许出现小数价格。
            if (useCredits)
                return System.Math.Max(
                    1m,
                    System.Math.Ceiling(price));

            return decimal.Round(price, 2);
        }

        return price;
    }

    /// <summary>买一件物品：校验解锁天数、余额与容量 → 入库 → 扣钱。</summary>
    public bool BuyItem(BackpackItemData item)
    {
        if (item == null ||
            item.itemData == null ||
            item.count != 1)
            return false;

        var gate = FindAnyObjectByType<AInteractionGate>();

        if (gate == null ||
            !gate.CanAct ||
            Kurumi.Integration.GameBridge.DayLocked)
            return false;

        var stock = StockController.Instance;
        var bag = BackpackController.Instance;

        if (stock == null || bag == null)
            return false;

        // 检查商品是否仍在当日货架。
        if (stockedDay != CurrentDay())
            return false;

        var source = todayStock.Find(
            x => x != null &&
            x.itemName == item.itemData.itemName);

        if (source == null)
        {
            SettlementToast.Notify("该商品已售罄", false);
            return false;
        }

        if (enforceUnlockDay &&
            !source.IsUnlocked(CurrentDay()))
            return false;

        bool useCredits =
            Kurumi.Economy.CreditEconomy.Enabled;

        decimal price = ShopPrice(source);

        if (price < 0m || (useCredits && price > int.MaxValue))
            return false;

        if (useCredits)
        {
            if (Kurumi.Economy.CreditEconomy.Credits < price)
            {
                SettlementToast.Notify(
                    $"信用点不足，需要 {price} 点",
                    false);

                return false;
            }
        }
        else if (stock.Money < price)
        {
            SettlementToast.Notify("现金不足", false);
            return false;
        }

        item.itemData = (ItemData)source.Clone();

        // 免费购入的信用点商品不可再次出售。
        item.freeCount =
            useCredits && price == 0m ? 1 : 0;

        // 先扣除购买费用。
        if (useCredits)
        {
            if (!Kurumi.Economy.CreditEconomy
                .TrySpend((int)price))
                return false;
        }
        else
        {
            stock.Money -= price;
        }

        // 入库失败则退还全部购买费用。
        if (!bag.AddItem(item))
        {
            if (useCredits)
            {
                Kurumi.Economy.CreditEconomy.Add(
                    (int)price);
            }
            else
            {
                stock.Money += price;
            }

            SettlementToast.Notify(
                "背包槽位或容量不足",
                false);

            return false;
        }

        // 只有购买成功才移除商品。
        todayStock.Remove(source);

        SettlementToast.Notify(
            "购买成功：" + source.itemName,
            true);

        return true;
    }
}
