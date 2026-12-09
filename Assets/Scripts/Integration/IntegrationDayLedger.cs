namespace Kurumi.Integration
{
    // Pure state guard: reserve each transition before calling legacy code.
    public sealed class IntegrationDayLedger
    {
        public enum DayPhase { Active, Settling, Settled, Advancing, Faulted }

        public int Day { get; private set; } = 1;
        public int SettlementCount { get; private set; }
        public int AdvanceCount { get; private set; }
        public DayPhase Phase { get; private set; } = DayPhase.Active;

        /// <summary>
        /// I03：读档时直接恢复日号与阶段，不走 TryBegin* 那套状态机。
        /// settled=true 表示这一天已经结算过、正等玩家点「进入次日」。
        /// </summary>
        public void Restore(int day, bool settled)
        {
            if (day < 1) throw new System.ArgumentOutOfRangeException(nameof(day));
            Day = day;
            SettlementCount = settled ? System.Math.Max(SettlementCount, 1) : SettlementCount;
            Phase = settled ? DayPhase.Settled : DayPhase.Active;
        }

        public bool TryBeginSettlement()
        {
            if (Phase != DayPhase.Active) return false;
            Phase = DayPhase.Settling;
            return true;
        }

        public void CompleteSettlement()
        {
            if (Phase != DayPhase.Settling)
                throw new System.InvalidOperationException("No settlement is in progress.");
            SettlementCount++;
            Phase = DayPhase.Settled;
        }

        public bool TryBeginNextDay()
        {
            if (Phase != DayPhase.Settled) return false;
            Phase = DayPhase.Advancing;
            return true;
        }

        public void CompleteNextDay()
        {
            if (Phase != DayPhase.Advancing)
                throw new System.InvalidOperationException("No day transition is in progress.");
            Day++;
            AdvanceCount++;
            Phase = DayPhase.Active;
        }

        // A failed legacy callback may already have changed money; never retry it automatically.
        public void MarkFaulted() { Phase = DayPhase.Faulted; }

        public static float PercentToMultiplier(float percent)
        {
            if (float.IsNaN(percent) || float.IsInfinity(percent))
                throw new System.ArgumentOutOfRangeException(nameof(percent));
            return 1f + percent / 100f;
        }
    }
}
