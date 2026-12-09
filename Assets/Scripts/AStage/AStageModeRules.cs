using System;
using Kurumi.Core;

public static class AStageModeRules
{
    // 检查游戏天数模式和玩法模式是否合法。
    public static bool IsValidMode(
        int modeDays, GameMode.Style style)
    {
        return Array.IndexOf(GameMode.Order, modeDays) >= 0 &&
            Enum.IsDefined(typeof(GameMode.Style), style);
    }

    // 根据指定的天数模式检查当前日期。
    public static bool IsValidDay(int day, int modeDays)
    {
        return day >= 1 &&
            Array.IndexOf(GameMode.Order, modeDays) >= 0 &&
            day <= GameMode.ToDueDay(modeDays);
    }
}