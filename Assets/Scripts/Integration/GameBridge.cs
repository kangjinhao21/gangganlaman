using System;
using UnityEngine;
using UnityEngine.UI;

namespace Kurumi.Integration
{
    [DefaultExecutionOrder(100)]
    public sealed class GameBridge : MonoBehaviour
    {
        [SerializeField] private TimeController clock;
        [SerializeField] private CardBoardController cardBoard;
        [SerializeField] private CardTestUI cardUI;
        [SerializeField] private StockController economy;
        [SerializeField] private InformationWindowController readers;
        [SerializeField] private CanvasGroup tradingGroup;
        [SerializeField] private Button nextDayButton;
        [Tooltip("Integration test charge copied from the existing StockDebug.money value; not a new production rule.")]
        [Min(0)][SerializeField] private int settlementCharge = 100;

        private readonly IntegrationDayLedger ledger = new IntegrationDayLedger();
        private bool bound;
        private bool pendingPresentation;
        private bool configured;

        public int CurrentDay => ledger.Day;
        public int SettlementCount => ledger.SettlementCount;
        public int DayAdvanceCount => ledger.AdvanceCount;
        public bool CanAct => isActiveAndEnabled && configured &&
            ledger.Phase == IntegrationDayLedger.DayPhase.Active;

        /// <summary>日终结算后为 true：打工、商店等行动在进入次日之前都要暂停。</summary>
        public static bool DayLocked { get; private set; }
        public bool HasPendingSettlementPresentation => pendingPresentation;
        public IntegrationSettlementSnapshot LastSettlement { get; private set; }
        public event Action<IntegrationSettlementSnapshot> SettlementCompleted;
        public event Action<IntegrationSettlementSnapshot> SettlementReadyForDisplay;
        public event Action<int> NewDayStarted;

        private void Awake()
        {
            configured = clock && cardBoard && cardUI && economy &&
                tradingGroup && nextDayButton && settlementCharge >= 0;
            if (!configured)
            {
                Debug.LogError("[Integration] GameBridge has invalid scene references.", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            if (!configured || bound) return;
            cardBoard.CardRevealed += HandleCardRevealed;
            cardBoard.DayEndRequested += HandleDayEnd;
            if (readers) readers.ReadingClosed += HandleReadingClosed;
            bound = true;
            DayLocked = false;   // 新场景/重新启用时解除结算锁
            RefreshControls();
        }

        private void Start() { RefreshControls(); }

        private void OnDisable()
        {
            if (!bound) return;
            if (cardBoard)
            {
                cardBoard.CardRevealed -= HandleCardRevealed;
                cardBoard.DayEndRequested -= HandleDayEnd;
            }
            if (readers) readers.ReadingClosed -= HandleReadingClosed;
            bound = false;
            if (tradingGroup) tradingGroup.interactable = false;
            if (nextDayButton) nextDayButton.interactable = false;
        }

        private void HandleCardRevealed(float percent)
        {
            if (!CanAct) return;
            // A 发布的是百分比点（+10 表示 +10%），经济层按百分比处理
            economy.ApplyPriceChangePercent(percent);
        }

        public void RequestEndDay()
        {
            if (!CanAct || (readers && readers.IsReading)) return;
            cardBoard.RequestEndDay();
        }

        private void HandleDayEnd()
        {
            if (!ledger.TryBeginSettlement()) return;
            RefreshControls();
            try
            {
                decimal cashBefore = economy.Money;
                decimal price = economy.Stock.price;
                int shares = economy.Stock.has;
                economy.SettleDay(settlementCharge);
                LastSettlement = new IntegrationSettlementSnapshot(
                    ledger.Day, cashBefore, economy.Money, price, shares, settlementCharge);
                ledger.CompleteSettlement();
                DayLocked = true;   // 结算完成：锁住打工与商店，直到进入次日
            }
            catch (Exception exception)
            {
                ledger.MarkFaulted();
                Debug.LogException(exception, this);
                RefreshControls();
                return;
            }

            pendingPresentation = true;
            RefreshControls();
            Debug.Log($"[Integration] Settled day {CurrentDay} once; cash={LastSettlement.CashAfter}.", this);
            SettlementCompleted?.Invoke(LastSettlement);
            PresentSettlementIfPossible();
        }

        private void HandleReadingClosed()
        {
            PresentSettlementIfPossible();
            RefreshControls();
        }

        private void PresentSettlementIfPossible()
        {
            if (!pendingPresentation || (readers && readers.IsReading)) return;
            pendingPresentation = false;
            Debug.Log($"[Integration] Settlement ready for display: day {LastSettlement.Day}.", this);
            // T00-T02 preserve existing UI; a settlement view can subscribe later.
            SettlementReadyForDisplay?.Invoke(LastSettlement);
        }

        public void StartNextDay() { TryStartNextDay(); }

        public bool TryStartNextDay()
        {
            if (!isActiveAndEnabled || !configured || (readers && readers.IsReading) ||
                !ledger.TryBeginNextDay()) return false;
            pendingPresentation = false;
            RefreshControls();
            try
            {
                economy.StartNewDay();
                // ResetDay alone emits DayStarted; never emit a duplicate notification here.
                clock.ResetDay(clock.DailyMax);
                cardBoard.ResetBoard();
                cardUI.RefreshForNewDay();
                ledger.CompleteNextDay();
                DayLocked = false;   // 新的一天：解除结算锁
            }
            catch (Exception exception)
            {
                ledger.MarkFaulted();
                Debug.LogException(exception, this);
                RefreshControls();
                return false;
            }
            RefreshControls();
            Debug.Log($"[Integration] Started day {CurrentDay} once.", this);
            NewDayStarted?.Invoke(CurrentDay);
            return true;
        }

        private void RefreshControls()
        {
            if (tradingGroup) tradingGroup.interactable = CanAct;
            if (nextDayButton)
                nextDayButton.interactable = isActiveAndEnabled && configured &&
                    ledger.Phase == IntegrationDayLedger.DayPhase.Settled &&
                    (!readers || !readers.IsReading);
        }
    }

    public sealed class IntegrationSettlementSnapshot
    {
        public int Day { get; }
        public decimal CashBefore { get; }
        public decimal CashAfter { get; }
        public decimal ClosingPrice { get; }
        public int SharesLiquidated { get; }
        public int Charge { get; }

        public IntegrationSettlementSnapshot(int day, decimal before, decimal after,
            decimal price, int shares, int charge)
        {
            Day = day;
            CashBefore = before;
            CashAfter = after;
            ClosingPrice = price;
            SharesLiquidated = shares;
            Charge = charge;
        }
    }
}
