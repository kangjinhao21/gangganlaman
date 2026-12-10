using System;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// 投资类道具结算器：投资保险 / 杠杆协议 / 止损协议。
/// 数值来源《道具与商店表》：杠杆 ×1.5、保险补偿亏损 50%（单次最多 60 元）、止损最大亏损 8%。
///
/// 用法：玩家在背包里"使用"道具 → 记为待生效 → 下一次翻牌（StockController.ApplyPriceChangePercent）
/// 时生效并消耗。按策划表"单次翻牌投资类道具上限 1"，一次翻牌只允许一件投资道具生效。
/// </summary>
public class InvestmentItemResolver : MonoBehaviour
{
    public static InvestmentItemResolver Instance { get; set; }

    [Header("策划数值（道具与商店表）")]
    [SerializeField] private float leverageMultiplier = 1.5f;      // 杠杆协议：盈亏放大倍数
    [SerializeField] private float insuranceRefundRatio = 0.5f;    // 投资保险：亏损补偿比例
    [SerializeField] private float insuranceMaxRefund = 60f;       // 投资保险：单次补偿上限（元）
    [SerializeField] private float stopLossMaxDropPercent = 8f;    // 止损协议：跌幅上限（百分点）
    [Tooltip("投资类道具最大作用本金（道具与商店表：1000 元）")]
    [SerializeField] private float maxCoveredPrincipal = 1000f;

    /// <summary>道具被激活（等待下一次翻牌）。参数为道具名，接 UI 提示用。</summary>
    public event UnityAction<string> OnEffectActivated;

    ItemData pending;

    public bool HasPending => pending != null;

    // ================= 存档 =================

    /// <summary>待生效道具用名字存档，读档时再回查 ItemsDic（对象引用不能进 JSON）。</summary>
    public string CaptureState() => pending != null ? pending.itemName : "";

    public static bool ValidateState(string itemName) => true;

    public bool TryRestoreState(string itemName)
    {
        if (string.IsNullOrEmpty(itemName))
        {
            pending = null;
            return true;
        }

        ItemsDic dic = ItemsDic.Instance;
        ItemData template = dic != null ? dic.GetItemByName(itemName) : null;
        if (template == null ||
    !IsInvestmentEffect(template.effect))
        {
            Debug.LogWarning("[Investment] 存档里的待生效道具找不到：" + itemName);
            return false;
        }

        pending = template;
        return true;
    }

    /// <summary>开新局：清掉上一局没兑现的待生效道具。</summary>
    public void ResetForNewGame() => pending = null;
    public string PendingName => pending != null ? pending.itemName : null;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    public static bool IsInvestmentEffect(ItemEffect effect)
    {
        return effect == ItemEffect.Insurance ||
               effect == ItemEffect.Leverage ||
               effect == ItemEffect.StopLoss;
    }

    /// <summary>能不能激活（已有别的投资道具待生效时不能）。</summary>
    public bool CanActivate(ItemData item)
    {
        if (item == null ||
            !IsInvestmentEffect(item.effect))
            return false;

        if (pending != null)
        {
            Debug.LogWarning(
                $"[Investment] 已有“{pending.itemName}”待生效");

            return false;
        }

        return true;
    }

    /// <summary>激活一件投资道具，等下一次翻牌时生效。</summary>
    public bool Activate(ItemData item)
    {
        if (!CanActivate(item)) return false;

        pending = item;
        Debug.Log($"[Investment] 已激活“{item.itemName}”，下一次翻牌生效。");
        OnEffectActivated?.Invoke(item.itemName);
        return true;
    }

    /// <summary>取消待生效的道具（比如进入次日时）。</summary>
    public void ClearPending()
    {
        pending = null;
    }

    /// <summary>
    /// 修正翻牌产生的涨跌幅，并返回需要额外补给玩家的现金（保险补偿）。
    /// </summary>
    /// <param name="percent">原始涨跌幅，10 表示 +10%</param>
    /// <param name="price">翻牌前的股价</param>
    /// <param name="shares">当前持仓股数</param>
    /// <param name="cashDelta">输出：额外现金变化（保险补偿为正）</param>
    public float ResolvePercent(float percent, decimal price, int shares, out decimal cashDelta)
    {
        cashDelta = 0m;

        var item = pending;
        pending = null;          // 用掉即失效（一次性）
        if (item == null) return percent;

        // 道具与商店表："投资类道具最大作用本金 1000 元"。
        // 持仓总市值里超出 1000 的部分不享受杠杆 / 止损 / 保险，按覆盖比例折算。
        decimal position = shares > 0 ? shares * price : 0m;
        decimal covered = Math.Min(position, (decimal)Mathf.Max(0f, maxCoveredPrincipal));
        float coverRatio = position > 0m ? (float)(covered / position) : 0f;

        if (coverRatio <= 0f)
        {
            Debug.Log($"[Investment] “{item.itemName}”没有可用持仓（{shares} 股 × {price:0.00}），本次不生效。");
            return percent;
        }

        switch (item.effect)
        {
            case ItemEffect.StopLoss:
            {
                // 只保护本金 1000 以内的那部分：覆盖部分最多亏 8%，未覆盖部分按原跌幅照常亏。
                if (percent < 0f && position > 0m)
                {
                    decimal lossPct = (decimal)(-percent / 100f);
                    decimal capPct = (decimal)(stopLossMaxDropPercent / 100f);
                    decimal uncovered = position - covered;
                    decimal totalLoss = covered * System.Math.Min(lossPct, capPct) + uncovered * lossPct;
                    decimal rawLoss = position * lossPct;
                    bool capped = totalLoss < rawLoss;
                    float cappedPercent = -(float)(totalLoss / position * 100m);
                    if (capped)
                    {
                        Debug.Log($"[Investment] 止损协议生效：{percent:0.##}% 截断为 {cappedPercent:0.##}%（覆盖本金 ?{covered:0.00}，未覆盖 ?{uncovered:0.00}）");
                        percent = cappedPercent;
                    }
                }
                break;
            }

            case ItemEffect.Leverage:
            {
                // 只有被覆盖的那部分仓位享受放大倍数
                float multiplier = 1f + (leverageMultiplier - 1f) * coverRatio;
                Debug.Log($"[Investment] 杠杆协议生效：{percent:0.##}% × {multiplier:0.###}（覆盖本金 ?{covered:0.00}）= {percent * multiplier:0.##}%");
                percent *= multiplier;
                break;
            }

            case ItemEffect.Insurance:
                if (percent < 0f && shares > 0 && price > 0m)
                {
                    decimal loss = covered * (decimal)(-percent / 100f);
                    decimal refund = Math.Min(loss * (decimal)insuranceRefundRatio,
                                              (decimal)insuranceMaxRefund);
                    cashDelta = Math.Round(refund, 2, MidpointRounding.AwayFromZero);
                    Debug.Log($"[Investment] 投资保险生效：覆盖本金 ?{covered:0.00} 浮亏 {loss:0.00}，补偿 {cashDelta:0.00}");
                }
                else
                {
                    Debug.Log($"[Investment] 投资保险未触发（本次 {percent:0.##}%，持仓 {shares} 股）。");
                }
                break;
        }

        // 记入道具台账（供「小久的状态」面板查看）
        string effectDetail;
        if (item.effect == ItemEffect.Insurance)
            effectDetail = cashDelta > 0m
                ? "\u6295\u8d44\u4fdd\u9669\uff1a\u672c\u6b21\u4e8f\u635f\u83b7\u5f97\u8865\u507f \u00a5" + cashDelta.ToString("0.00")
                : "\u6295\u8d44\u4fdd\u9669\uff1a\u672c\u6b21\u6ca1\u6709\u4e8f\u635f\uff0c\u672a\u4ea7\u751f\u8865\u507f";
        else if (item.effect == ItemEffect.Leverage)
            effectDetail = "\u6760\u6746\u534f\u8bae\uff1a\u672c\u6b21\u6da8\u8dcc\u5e45\u6309\u8986\u76d6\u7387\u653e\u5927 1.5 \u500d";
        else
            effectDetail = "\u6b62\u635f\u534f\u8bae\uff1a\u672c\u6b21\u8dcc\u5e45\u88ab\u622a\u65ad\u5728\u8986\u76d6\u672c\u91d1 8% \u4ee5\u5185";

        Kurumi.Core.ItemUsageLog.Add(
            item.itemName,
            cashDelta > 0m
                ? item.itemName + " \u5df2\u751f\u6548\uff0c\u8865\u507f \u00a5" + cashDelta.ToString("0.00")
                : item.itemName + " \u5df2\u7ed3\u7b97",
            effectDetail,
            cashDelta);

        return percent;
    }
}
