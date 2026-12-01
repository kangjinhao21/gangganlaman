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
        // 2.5ĞŞ¸Ä£ºÊÇ·ñÊ¹ÓÃÍ¬Ò»¸ö°´Å¥½áÊøµ±ÌìºÍ½øÈë´ÎÈÕ¡£
        [SerializeField] private bool useSingleDayButton = false;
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

        /// <summary>æ—¥ç»ˆç»“ç®—åä¸º trueï¼šæ‰“å·¥ã€å•†åº—ç­‰è¡ŒåŠ¨åœ¨è¿›å…¥æ¬¡æ—¥ä¹‹å‰éƒ½è¦æš‚åœã€‚</summary>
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
            DayLocked = false;   // æ–°åœºæ™¯/é‡æ–°å¯ç”¨æ—¶è§£é™¤ç»“ç®—é”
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
            // A å‘å¸ƒçš„æ˜¯ç™¾åˆ†æ¯”ç‚¹ï¼ˆ+10 è¡¨ç¤º +10%ï¼‰ï¼Œç»æµå±‚æŒ‰ç™¾åˆ†æ¯”å¤„ç†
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
                DayLocked = true;   // ç»“ç®—å®Œæˆï¼šé”ä½æ‰“å·¥ä¸å•†åº—ï¼Œç›´åˆ°è¿›å…¥æ¬¡æ—¥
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
                DayLocked = false;   // æ–°çš„ä¸€å¤©ï¼šè§£é™¤ç»“ç®—é”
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

        //2.5ÏÂ·½´Ë·½·¨Ò²ÓĞĞŞ¸Ä
        private void RefreshControls()
        {
            // µ±ÌìÎ´½áÊøÊ±ÔÊĞí¹ÉÆ±½»Ò×¡£
            if (tradingGroup)
                tradingGroup.interactable = CanAct;

            if (nextDayButton)
            {
                // ¼ì²éµ±Ç°ÊÇ·ñÔÊĞí½øÈë´ÎÈÕ¡£
                bool canEnterNextDay =
                    isActiveAndEnabled && configured &&
                    ledger.Phase == IntegrationDayLedger.DayPhase.Settled &&
                    (!readers || !readers.IsReading);

                // µ¥°´Å¥Ä£Ê½ÏÂ£¬µ±Ìì½øĞĞÖĞÒ²ÔÊĞíµã»÷¡£
                if (useSingleDayButton)
                    nextDayButton.interactable =
                        CanAct || canEnterNextDay;
                else
                    nextDayButton.interactable =
                        canEnterNextDay;
            }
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