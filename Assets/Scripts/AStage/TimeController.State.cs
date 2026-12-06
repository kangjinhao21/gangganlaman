using System;
using UnityEngine;

public partial class TimeController
{
    [Serializable]
    public class State { public int remaining, dailyMax, coffeeAddedToday; }
    public State CaptureState() => new State {
        remaining = Remaining, dailyMax = DailyMax, coffeeAddedToday = coffeeAddedToday };
    public bool ValidateState(State state) => state != null && state.dailyMax == 10 &&
        state.remaining >= 0 && state.remaining <= state.dailyMax &&
        state.coffeeAddedToday >= 0 && state.coffeeAddedToday <= 1;
    public void RestoreState(State state)
    {
        if (!ValidateState(state)) throw new ArgumentException("时间存档无效。");
        Remaining = state.remaining; DailyMax = state.dailyMax;
        coffeeAddedToday = state.coffeeAddedToday;
        // 直接恢复数值，不触发换日或扣时。
    }
    public void RefreshAfterRestore() { TimeChanged?.Invoke(Remaining); }
}
