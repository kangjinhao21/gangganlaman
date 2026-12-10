using System;
using UnityEngine;
public enum ItemType 
{
    Time,
    Information,
    Risk,
    Speculation

}

/// <summary>道具的具体效果。Auto = 按旧的 ItemType 判断，保持老资产可用。</summary>
public enum ItemEffect
{
    Auto,
    GainTime,           // 速溶咖啡：立刻 +1 格时间
    ReduceInfoCost,     // 高速网络：当日下一次信息阅读少 1 格
    ReduceMailWait,     // 邮件加急券：减少邮件等待 2 格
    RaiseAccuracy,      // 谣言鉴别器：情报准确率 80%
    InfoDiscount,       // 临时订阅会员：每次信息阅读少 1 格，共 2 次
    Insurance,          // 投资保险：亏损补偿 50%，单次最多 60 元
    Leverage,           // 杠杆协议：本次翻牌盈亏 ×1.5
    StopLoss,           // 止损协议：本次翻牌跌幅最多 8%

    // ===== 以下仅 ALL IN 模式使用，交给 Kurumi.Core.AllModeEffects 执行 =====
    AllVolatility,       // 加注！今天涨跌幅 x3
    AllWorkAsset,        // 能工智人：打工收入 = 总资产 1%，最少 200
    AllGamble,           // 孤注一掷：50% 得 4 倍总资产 / 50% 只剩 25%
    AllLiquidationFloor, // 屹立不倒：亏损或爆仓时资产保底回到警戒线
    AllBagSlot,          // 背包扩容：背包 +1 格
    AllShopSlot,         // 商店扩容：当天货架 +1 件（最多 6）
    AllFreezeTimer,      // 砸瓦鲁多：暂停 ALL 倒计时 10 秒
    AllGrudge,           // 强者思维：长期，上次跌多少，下次涨幅加成 5%
    AllDeadWood,         // 棍木：没有效果
    AllWeakMind,         // 弱者思维：今天不能翻牌买卖，但打工 0.5% 资产，最少 100
    AllRevive,           // 遍历死地而后生：破产保本金清债，至少 5000

    // ===== 后续补充的 ALL IN 道具 =====
    AllTT4,              // 每天时间上限 +2
    AllTT2,              // 立刻回满今天时间
    AllLuckyWall,        // 持有期间跌幅翻成涨幅
    AllBindKing,         // 满时间使用：结束今天，明天首翻 +100%
    AllPerseverance,     // 打工收益永久 +5%
    AllHajia,            // 下一次翻牌必涨
    AllClearEvents,      // 清空当天事件
    AllGenerateItems,    // 随机获得两件道具
    AllRandomEvent,      // 随机触发一个事件
    AllPauseAtAction,    // 倒计时暂停到下次点击
    AllSoaring,          // 蒸蒸日上：N 秒内每次跳动都必涨
    AllCountdownBonus,   // 砸砸瓦鲁多：倒计时永久 +N 秒
        AllOrNothing,        // 所有或一无所有：现金 x15，再按现金全额贷高利贷
        AllMagnitudeUp,      // 涨幅升级：永久 +N% 涨幅
    AllMagnitudeSwing,

    // 信用点经济类道具。
    AllCreditInterestCap,
    AllCreditCashInterest,
    AllCreditRewardBonus,
    AllCreditDoubleInterest,

    // ===== 标记类道具（ALL 专属，显式编号避免资源错位）=====
    MarkTriangle = 600,
    MarkDollar = 601,
    MarkSquare = 602,
    MarkStar = 603,
    MarkUp = 604,
    MarkDown = 605,
    MarkClear = 606,

}


// 这个特性会在 Unity 编辑器的 Assets -> Create 菜单中生成一个快捷入口
[CreateAssetMenu(fileName = "NewItemData", order = 1)]
public class ItemData : ScriptableObject
{
    [Header("基础信息")]
    public string itemName;
    public ItemType ItemType;
    public Sprite icon;
    public bool timely;
    public bool canUse;
    public int size;
    public float price;
    [Tooltip("第几天起可以在商店买到（1 = 开局就有）")]
    public int unlockDay = 1;
    [Tooltip("上架权重，越大越容易刷出来")]
    public int shopWeight = 100;
    [Tooltip("只在 ALL IN 模式的商店里出现")]
    public bool allModeOnly;

    [Tooltip("每天最多用几次；0 = 不限")]
    public int dailyUseLimit;

    [Tooltip("整局最多用几次；0 = 不限")]
    public int runUseLimit;
    [Tooltip("具体效果；Auto = 按 ItemType 走旧逻辑")]
    public ItemEffect effect = ItemEffect.Auto;
    [TextArea(10, 50)]
    public string text;

    //  [Header("属性")]

    public ItemData Clone()
    {
        // MemberwiseClone 是 C# 自带的浅拷贝魔法方法
        return Instantiate(this);
    }

    /// <summary>该道具在第 day 天是否已经解锁上架。</summary>
    public bool IsUnlocked(int day) => day >= Mathf.Max(1, unlockDay);
}
