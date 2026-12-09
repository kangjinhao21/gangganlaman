using System;
using UnityEngine;
using Kurumi.Core;

public partial class TimeController
{
    [Serializable]
    public class State
    {
        public int remaining;
        public int dailyMax;
        public int coffeeAddedToday;
    }

    public static bool IsValidDailyMax(
    int dailyMax, GameMode.Style style)
    {
        return style == GameMode.Style.AllIn
            ? dailyMax >= 12 &&
              (dailyMax - 12) % 2 == 0
            : dailyMax == 12;
    }

    public State CaptureState()
    {
        return new State
        {
            remaining = Remaining,
            dailyMax = DailyMax,
            coffeeAddedToday = coffeeAddedToday
        };
    }

    public bool ValidateState(State state)
    {
        return ValidateState(state, GameMode.CurrentStyle);
    }

    public bool ValidateState(State state, GameMode.Style style)
    {
        if (state == null)
            return false;

        bool validMax = style == GameMode.Style.AllIn
            ? state.dailyMax >= 12 &&
              (state.dailyMax - 12) % 2 == 0
            : state.dailyMax == 12;

        return validMax &&
            state.remaining >= 0 &&
            state.remaining <= state.dailyMax &&
            state.coffeeAddedToday >= 0 &&
            state.coffeeAddedToday <= 1;
    }

    public void RestoreState(State state)
    {
        RestoreState(state, GameMode.CurrentStyle);
    }

    public void RestoreState(State state, GameMode.Style style)
    {
        if (!ValidateState(state, style))
            throw new ArgumentException("时间存档无效。");

        Remaining = state.remaining;
        DailyMax = state.dailyMax;
        coffeeAddedToday = state.coffeeAddedToday;
    }

    public void RefreshAfterRestore()
    {
        TimeChanged?.Invoke(Remaining);
    }
}