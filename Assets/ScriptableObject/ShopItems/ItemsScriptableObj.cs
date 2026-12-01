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
    StopLoss            // 止损协议：本次翻牌跌幅最多 8%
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
