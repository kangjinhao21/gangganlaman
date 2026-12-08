using System.Collections.Generic;

/// <summary>单只股票的价格与持仓状态（纯数据，不依赖 MonoBehaviour）。</summary>
public class Stock
{
    /// <summary>每一天的基准价（策划数值确认前先用测试值）。</summary>
    public const decimal DefaultBasePrice = 100m;

    private const int MaxHistory = 200;

    public string id = "";
    public decimal price;
    public int has = 0;          // 持有份额
    public decimal initial = 0;  // 投入本金
    public List<decimal> history = new List<decimal>();

    public Stock() : this(DefaultBasePrice) { }

    public Stock(decimal basePrice)
    {
        price = basePrice > 0m ? basePrice : DefaultBasePrice;
    }

    /// <summary>按百分比调整：+10 表示上涨 10%，-5 表示下跌 5%。</summary>
    public void ApplyPriceChangePercent(float percent)
    {
        if (float.IsNaN(percent) || float.IsInfinity(percent)) return;
        ApplyPriceMultiplier(1f + percent / 100f);
    }

    /// <summary>按乘数调整：1.1 表示上涨 10%。调试按钮沿用这个语义。</summary>
    public void ApplyPriceMultiplier(float multiplier)
    {
        if (float.IsNaN(multiplier) || float.IsInfinity(multiplier) || multiplier <= 0f) return;

        history.Add(price);
        if (history.Count > MaxHistory) history.RemoveAt(0);

        price *= (decimal)multiplier;
        if (price < 0m) price = 0m;
    }

    public void StartNewDay() => StartNewDay(DefaultBasePrice);

    /// <summary>进入次日：价格回到基准价，清空持仓与历史。</summary>
    /// <summary>ALL IN：进入次日只换价、清走势，持仓原样带过去。</summary>
    public void StartNewDayKeepHoldings(decimal basePrice)
    {
        price = basePrice > 0m ? basePrice : DefaultBasePrice;
        history.Clear();
    }

    public void StartNewDay(decimal basePrice)
    {
        price = basePrice > 0m ? basePrice : DefaultBasePrice;
        has = 0;
        initial = 0;
        history.Clear();
    }
}
