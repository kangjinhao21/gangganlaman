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
            return cardIndex >= 0 &&
                Count(cardIndex) < MaxMarksPerCard;
        }

        public static bool TryAdd(int cardIndex, CardMark kind)
        {
            if (kind == CardMark.None ||
                !System.Enum.IsDefined(typeof(CardMark), kind) ||
                !CanAdd(cardIndex))
            {
                return false;
            }

            if (!marks.TryGetValue(cardIndex, out var list))
            {
                list = new List<CardMark>(MaxMarksPerCard);

                marks[cardIndex] = list;
            }

            list.Add(kind);

            return true;
        }

        public static void Clear(int cardIndex) => marks.Remove(cardIndex);



        /// <summary>这张牌身上有没有印记。</summary>
        public static bool Has(int cardIndex)
        {
            return marks.TryGetValue(cardIndex, out var list) && list.Count > 0;
        }

        /// <summary>选牌模式下牌面显示的印记文字。</summary>
        public static string Describe(int cardIndex)
        {
            if (!marks.TryGetValue(cardIndex, out var list) || list.Count == 0)
                return "?";

            var sb = new System.Text.StringBuilder();
            foreach (var m in list)
            {
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(Symbol(m));
            }
            return sb.ToString();
        }

        private static string Symbol(CardMark m)
        {
            switch (m)
            {
                case CardMark.Triangle: return "△";
                case CardMark.Dollar: return "$";
                case CardMark.Square: return "□";
                case CardMark.Star: return "★";
                case CardMark.Up: return "↑";
                case CardMark.Down: return "↓";
                default: return "?";
            }
        }

        /// <summary>存档用：index:kind,kind;index:kind</summary>
        public static string Serialize()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var kv in marks)
            {
                if (kv.Value.Count == 0) continue;
                if (sb.Length > 0) sb.Append(';');
                sb.Append(kv.Key).Append(':');
                for (int i = 0; i < kv.Value.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    sb.Append((int)kv.Value[i]);
                }
            }
            return sb.ToString();
        }

        // 解析印记存档，但不修改当前游戏数据。
        private static bool TryParseState(
            string raw,
            int cardCount,
            out Dictionary<int, List<CardMark>> parsed)
        {
            parsed = new Dictionary<int, List<CardMark>>();

            if (cardCount <= 0)
                return false;

            // 没有任何印记是合法状态。
            if (string.IsNullOrEmpty(raw))
                return true;

            foreach (string entry in raw.Split(';'))
            {
                string[] parts = entry.Split(':');

                if (parts.Length != 2)
                    return false;

                if (!int.TryParse(parts[0], out int index))
                    return false;

                // 编号必须处于实际牌阵范围内。
                if (index < 0 || index >= cardCount)
                    return false;

                // 同一张牌不能出现重复存档条目。
                if (parsed.ContainsKey(index))
                    return false;

                string[] values = parts[1].Split(',');

                if (values.Length == 0 ||
                    values.Length > MaxMarksPerCard)
                {
                    return false;
                }

                var list =
                    new List<CardMark>(MaxMarksPerCard);

                foreach (string value in values)
                {
                    if (!int.TryParse(value, out int number))
                        return false;

                    CardMark kind = (CardMark)number;

                    if (kind == CardMark.None ||
                        !System.Enum.IsDefined(
                            typeof(CardMark), kind))
                    {
                        return false;
                    }

                    list.Add(kind);
                }

                parsed.Add(index, list);
            }

            return true;
        }

        // 供存档系统提前验证。
        public static bool ValidateState(
            string raw,
            int cardCount)
        {
            return TryParseState(
                raw,
                cardCount,
                out _);
        }

        // 全部数据验证成功后才替换现有印记。
        public static void Deserialize(
            string raw,
            int cardCount = int.MaxValue)
        {
            if (!TryParseState(
                raw,
                cardCount,
                out var parsed))
            {
                throw new System.ArgumentException(
                    "印记存档数据非法");
            }

            marks.Clear();

            foreach (var pair in parsed)
            {
                marks.Add(pair.Key, pair.Value);
            }
        }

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

        /// <summary>结算 $ 与 ★（翻牌时调用一次）。</summary>
        public static void SettleExtras(int cardIndex)
        {
            if (!marks.TryGetValue(cardIndex, out var list)) return;

            var stock = Object.FindAnyObjectByType<StockController>();
            foreach (var m in list)
            {
                if (m == CardMark.Dollar)
                {
                    if (Random.value >= 0.5f) continue;
                    decimal asset = stock != null
                        ? stock.Money + (stock.Stock != null ? stock.Stock.has * stock.Stock.price : 0m)
                        : 0m;
                    decimal gain = System.Math.Max(200m, asset * 0.01m);
                    if (stock != null) stock.Money += gain;
                }
                else if (m == CardMark.Star)
                {
                    Kurumi.Economy.CreditEconomy.Add(1);
                }
            }
        }

        /// <summary>翻牌方向修正：▲▼ 只改「涨还是跌」，幅度由三角倍率负责。</summary>
        public static float AdjustDirection(int cardIndex, float percent)
        {
            int bonus = ChanceBonus(cardIndex);
            if (bonus == 0) return percent;

            int chance = Mathf.Clamp(50 + bonus, 1, 99);
            bool up = Random.Range(0, 100) < chance;
            return up ? Mathf.Abs(percent) : -Mathf.Abs(percent);
        }
    }
}
