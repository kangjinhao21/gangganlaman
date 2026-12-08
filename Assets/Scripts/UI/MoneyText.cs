using System.Globalization;

namespace Kurumi.UI
{
    /// <summary>金额显示：一万以上用「万」，一亿以上用「亿」。</summary>
    public static class MoneyText
    {
        public static string Format(decimal value)
        {
            decimal abs = System.Math.Abs(value);

            if (abs >= 100000000m) return (value / 100000000m).ToString("0.00", CultureInfo.InvariantCulture) + "亿";
            if (abs >= 10000m) return (value / 10000m).ToString("0.00", CultureInfo.InvariantCulture) + "万";
            return value.ToString("0.00", CultureInfo.InvariantCulture);
        }

        public static string WithSymbol(decimal value) => "¥" + Format(value);
    }
}
