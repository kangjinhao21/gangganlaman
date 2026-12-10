using System.Collections.Generic;
using UnityEngine;

namespace Kurumi.Core
{
    /// <summary>
    /// 标记类道具（ALL 专属）：给牌盘上的牌打印记，翻牌时结算。
    /// 一张牌最多两个印记，可以重复；新局清空，跨天保留（存档里跟牌盘一起存）。
    /// </summary>
    public enum CardMark
    {
        None = 0,
        Triangle = 1, // 三角：这张牌的涨跌幅度翻倍
        Dollar = 2,   // $：翻牌时 50% 概率获得总资产 1%，至少 200
        Square = 3,   // 方块：若因这张牌导致下跌，跌幅归零；50% 概率印记消失
        Star = 4,     // 五角星：翻牌时获得 1 信用点
        Up = 5,       // ↑：这张牌涨的概率 +5%
        Down = 6,     // ↓：这张牌跌的概率 +5%
    }

    public static class CardMarks
    {
        public const int MaxMarksPerCard = 2;

        private static readonly Dictionary<int, List<CardMark>> marks =
            new Dictionary<int, List<CardMark>>();

        public static void Reset() => marks.Clear();

        public static IReadOnlyList<CardMark> Get(int cardIndex)
        {
            return marks.TryGetValue(cardIndex, out var list) ? list : null;
        }

        public static int Count(int cardIndex)
        {
            return marks.TryGetValue(cardIndex, out var list) ? list.Count : 0;
        }

        public static bool CanAdd(int cardIndex)
        {
            return Count(cardIndex) < MaxMarksPerCard;
        }

        public static bool TryAdd(int cardIndex, CardMark kind)
        {
            if (kind == CardMark.None || !CanAdd(cardIndex)) return false;
            if (!marks.TryGetValue(cardIndex, out var list))
            {
                list = new List<CardMark>(MaxMarksPerCard);
                marks[cardIndex] = list;
            }
            list.Add(kind);
            return true;
        }

        public static void Clear(int cardIndex) => marks.Remove(cardIndex);

        /// <summary>该牌的涨概率修正（百分点）：↑ +5，↓ -5，可叠加。</summary>
        public static int ChanceBonus(int cardIndex)
        {
            if (!marks.TryGetValue(cardIndex, out var list)) return 0;
            int bonus = 0;
            foreach (var m in list)
            {
                if (m == CardMark.Up) bonus += 5;
                else if (m == CardMark.Down) bonus -= 5;
            }
            return bonus;
        }

        /// <summary>▲ 的幅度倍率：每个三角 ×2。</summary>
        public static float MagnitudeFactor(int cardIndex)
        {
            if (!marks.TryGetValue(cardIndex, out var list)) return 1f;
            float f = 1f;
            foreach (var m in list)
                if (m == CardMark.Triangle) f *= 2f;
            return f;
        }

        /// <summary>方块：把这次下跌归零，并按 50% 概率消耗掉一个方块印记。</summary>
        public static bool TryBlockDrop(int cardIndex)
        {
            if (!marks.TryGetValue(cardIndex, out var list)) return false;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (list[i] != CardMark.Square) continue;
                if (Random.value < 0.5f)
                {
                    list.RemoveAt(i);
                    if (list.Count == 0) marks.Remove(cardIndex);
                }
                return true;
            }
            return false;
        }

        /// <summary>翻牌结算：返回修正后的幅度，并结算 $ 与 ★。</summary>
        public static float ApplyFlip(int cardIndex, float percent, decimal money, decimal[] asset)
        {
            if (!marks.TryGetValue(cardIndex, out var list)) return percent;

            percent *= MagnitudeFactor(cardIndex);

            foreach (var m in list)
            {
                if (m == CardMark.Dollar)
                {
                    if (Random.value >= 0.5f) continue;
                    decimal gain = asset != null && asset.Length > 0 ? asset[0] : 0m;
                    gain = System.Math.Max(200m, gain * 0.01m);
                    if (AssetSink.Instance != null)
                        AssetSink.Instance.AddMoney(gain);
                }
                else if (m == CardMark.Star)
                {
                    Kurumi.Economy.CreditEconomy.Add(1);
                }
            }

            if (percent < 0f && TryBlockDrop(cardIndex))
                percent = 0f;

            return percent;
        }
    }

    /// <summary>把标记效果结算回全局资产的最小适配层，由集成层实现。</summary>
    public interface IAssetSink { void AddMoney(decimal amount); }

    public static class AssetSink
    {
        public static IAssetSink Instance { get; set; }
    }
}
