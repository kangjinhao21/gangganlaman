using System;
using System.Globalization;

namespace Kurumi.Save
{
    // Unity JsonUtility 不直接支持 decimal 字段。
    // 使用不受系统地区设置影响的十进制字符串，旧存档仍可读取 float。
    public static class MoneySaveCodec
    {
        public static string Encode(decimal value) =>
            value.ToString(CultureInfo.InvariantCulture);

        public static bool TryRead(string exact, float legacy, int format,
            out decimal value)
        {
            value = 0m;
            if (format == 1)
            {
                if (string.IsNullOrEmpty(exact) ||
                    !decimal.TryParse(exact,
                        NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                        CultureInfo.InvariantCulture, out value))
                    return false;
                // 拒绝会被 decimal 自动舍入的损坏或超精度数据。
                return string.Equals(exact, Encode(value), StringComparison.Ordinal);
            }
            if (format != 0 || !string.IsNullOrEmpty(exact) ||
                float.IsNaN(legacy) || float.IsInfinity(legacy))
                return false;
            try { value = (decimal)legacy; return true; }
            catch (OverflowException) { return false; }
        }

        public static decimal Read(string exact, float legacy, int format)
        {
            if (!TryRead(exact, legacy, format, out decimal value))
                throw new ArgumentException("金额存档数据非法");
            return value;
        }
    }
}
