using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// 经济系统的唯一数据源：现金、股价、持仓都在这里改。
/// 其他模块只读数据、发请求，不直接改字段。
/// </summary>
public class StockController : MonoBehaviour
{
    public static StockController Instance { get; set; }

    public static event UnityAction OnInit;
    public event UnityAction<decimal> OnMoneyChanged;
    public event UnityAction<Stock> OnStockChanged;

    [Header("测试参数（策划确认后替换）")]
    [SerializeField] private int startingMoney = 1000;
    [SerializeField] private float basePrice = 100f;

    private PlayerModel playerModel;
    private bool settledToday;

    public decimal Money
    {
        get => playerModel.Money;
        set => playerModel.Money = value;
    }

    public Stock Stock
    {
        get => playerModel.Stock;
        set => playerModel.Stock = value;
    }

    /// <summary>当天是否已经结算过（防止生活费扣两次）。</summary>
    public bool SettledToday => settledToday;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        // 兜底：如果 GameRoot 没注入，这里也能独立跑起来
        var model = new PlayerModel();
        model.Money = startingMoney;
        model.Stock = new Stock((decimal)basePrice);
        BindModel(model);

        OnInit?.Invoke();
    }

    /// <summary>由 GameRoot 统一注入同一份 PlayerModel。</summary>
    public void InitPlayerModel(PlayerModel model)
    {
        if (model == null) return;
        BindModel(model);

        // 新建的存档默认给启动资金；已经有钱的存档不覆盖
        if (model.Money <= 0m) model.Money = startingMoney;
        if (model.Stock == null) model.Stock = new Stock((decimal)basePrice);
    }

    private void BindModel(PlayerModel model)
    {
        if (playerModel != null)
        {
            playerModel.OnMoneyChanged -= ForwardMoney;
            playerModel.OnStockChanged -= ForwardStock;
        }
        playerModel = model;
        playerModel.OnMoneyChanged += ForwardMoney;
        playerModel.OnStockChanged += ForwardStock;
    }

    private void OnDestroy()
    {
        if (playerModel != null)
        {
            playerModel.OnMoneyChanged -= ForwardMoney;
            playerModel.OnStockChanged -= ForwardStock;
        }
    }

    private void ForwardMoney(decimal value) => OnMoneyChanged?.Invoke(value);
    private void ForwardStock(Stock stock) => OnStockChanged?.Invoke(stock);

    // ================= 交易 =================

    /// <summary>按金额买入：份额 = 金额 / 当前股价（向下取整）。</summary>
    public bool BuyStock(decimal amount)
    {
        if (!Kurumi.Core.AllModeEffects.CanBuy)
        {
            SettlementToast.Notify("今天被事件限制，不能买股票。", false);
            return false;
        }

        var stock = playerModel.Stock;
        if (stock == null || stock.price <= 0m) return false;

        // 「梭哈！」事件期间：不认输入金额，直接押上全部现金
        if (Kurumi.Core.AllModeEffects.BuyAllToday) amount = playerModel.Money;

        if (amount <= 0m || amount > playerModel.Money) return false;

        int shares = (int)(amount / stock.price);
        if (shares <= 0) return false;

        decimal cost = shares * stock.price;
        stock.has += shares;
        stock.initial += cost;
        playerModel.Money -= cost;
        OnStockChanged?.Invoke(stock);
        return true;
    }

    /// <summary>按份额卖出。</summary>
    public bool SellStock(int shares)
    {
        var stock = playerModel.Stock;
        if (stock == null || shares <= 0) return false;
        if (stock.has < shares) return false;

        decimal income = shares * stock.price;
        playerModel.Money += income;
        stock.has -= shares;
        stock.initial -= income;
        if (stock.initial < 0m) stock.initial = 0m;
        OnStockChanged?.Invoke(stock);
        return true;
    }

    /// <summary>翻牌结果：百分比，+10 表示上涨 10%。投资类道具会在这里修正涨跌幅。</summary>
    public void ApplyPriceChangePercent(float percent)
    {
        ApplyPriceChangePercent(percent, true);
    }

    public void ApplyPriceChangePercent(
        float percent,
        bool resolveInvestment)
    {
        var stock = playerModel.Stock;

        if (stock == null)
            return;

        decimal cashDelta = 0m;

        var resolver = InvestmentItemResolver.Instance;

        // 只有主动翻牌才消耗待生效投资道具。
        if (resolveInvestment && resolver != null)
        {
            percent = resolver.ResolvePercent(
                percent,
                stock.price,
                stock.has,
                out cashDelta);
        }

        stock.ApplyPriceChangePercent(percent);

        if (cashDelta != 0m)
        {
            playerModel.Money += cashDelta;

            Debug.Log(
                $"[Stock] 投资保险补偿到账 {cashDelta:0.00}");
        }

        OnStockChanged?.Invoke(stock);
    }

    /// <summary>调试用：乘数，1.1 表示上涨 10%。</summary>
    public void ApplyPriceMultiplier(float multiplier)
    {
        var stock = playerModel.Stock;
        if (stock == null) return;
        stock.ApplyPriceMultiplier(multiplier);
        OnStockChanged?.Invoke(stock);
    }

    // ================= 日终 / 次日 =================

    /// <summary>日终结算：清仓 + 扣生活费。同一天重复调用会被拒绝。</summary>
    public bool SettleDay(decimal expense)
    {
        if (settledToday) return false;
        settledToday = true;

        var stock = playerModel.Stock;
        // ALL IN：结算不自动清仓，股票留到第二天，只清走势
        if (stock != null && stock.has > 0 && !Kurumi.Core.GameMode.IsAllIn) SellStock(stock.has);
        // 生活费最多扣到 0：负现金会被存档校验判为损坏，也会让 UI 显示成负数
        if (expense > 0m) playerModel.Money = System.Math.Max(0m, playerModel.Money - expense);

        // 投资类道具当日内未用掉就失效（"已激活效果在日终清空"）
        if (InvestmentItemResolver.Instance != null) InvestmentItemResolver.Instance.ClearPending();

        if (stock != null) OnStockChanged?.Invoke(stock);
        return true;
    }

    /// <summary>读档用：恢复"今日是否已结算"，避免读档后能重复结算。</summary>
    public void RestoreSettled(bool settled)
    {
        settledToday = settled;
    }

    /// <summary>进入次日：重置股价与打工次数，保留现金。</summary>
    // ALL IN 用来记住基准价，每天围绕它 ±10% 开盘
    private decimal allInInitialBasePrice;

    public bool StartNewDay()
    {
        Kurumi.Core.AllModeEffects.OnNewDay();
        return StartNewDay((decimal)basePrice);
    }

    public bool StartNewDay(decimal newBasePrice)
    {
        // 新的一天：上一天没用掉的投资类道具作废
        if (InvestmentItemResolver.Instance != null) InvestmentItemResolver.Instance.ClearPending();

        var stock = playerModel.Stock ?? new Stock(newBasePrice);
        // ALL IN：保留持仓与投入本金，只刷新价格、清空走势
        if (Kurumi.Core.GameMode.IsAllIn)
        {
            if (allInInitialBasePrice <= 0m) allInInitialBasePrice = newBasePrice;

            // ALL IN 不重置：以昨天的收盘价为基准随机涨跌 ±10%，且不低于初始价的 30%
            decimal yesterdayClose = stock.price > 0m ? stock.price : allInInitialBasePrice;
            float drift = UnityEngine.Random.Range(-0.1f, 0.1f);
            decimal opening = yesterdayClose * (decimal)(1f + drift);
            decimal floor = allInInitialBasePrice * 0.3m;
            if (opening < floor) opening = floor;
            if (opening <= 0m) opening = floor;
            stock.StartNewDayKeepHoldings(opening);
        }
        else
        {
            stock.StartNewDay(newBasePrice);
        }
        playerModel.Stock = stock;
        playerModel.WorkCount = PlayerModel.maxWorkCount;
        settledToday = false;
        OnStockChanged?.Invoke(stock);
        return true;
    }
}
