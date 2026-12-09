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
        // 2.5修改：是否使用同一个按钮结束当天和进入次日。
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

        /// <summary>鏃ョ粓缁撶畻鍚庝负 true锛氭墦宸ャ?佸晢搴楃瓑琛屽姩鍦ㄨ繘鍏ユ鏃ヤ箣鍓嶉兘瑕佹殏鍋溿??</summary>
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
            DayLocked = false;   // 鏂板満鏅?/閲嶆柊鍚敤鏃惰В闄ょ粨绠楅攣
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
            // A 鍙戝竷鐨勬槸鐧惧垎姣旂偣锛?+10 琛ㄧず +10%锛夛紝缁忔祹灞傛寜鐧惧垎姣斿鐞?
            economy.ApplyPriceChangePercent(percent);
        }

        public void RequestEndDay()
        {
            if (!CanAct || (readers && readers.IsReading)) return;
            cardBoard.RequestEndDay();
        }

        private bool debtCrushed;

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

                // ALL IN：结算日给贷款计息，负债吃穿全部资产就算被收走
                var margin = Kurumi.Economy.MarginAccount.Instance;
                if (margin != null && Kurumi.Core.GameMode.IsAllIn)
                {
                    margin.AccrueDailyInterest();

                    if (margin.IsDebtCrushing())
                    {
                        // 遍历死地而后生：破产前把债务一笔勾销，本局继续。
                        if (Kurumi.Core.AllModeEffects.TryConsumeBankruptcyClear())
                        {
                            margin.ClearDebtForSurvival();
                            global::SettlementToast.Notify("遍历死地而后生：债务一笔勾销。", true);
                        }
                        else
                        {
                            debtCrushed = true;
                        }
                    }
                }

                LastSettlement = new IntegrationSettlementSnapshot(
                    ledger.Day, cashBefore, economy.Money, price, shares, settlementCharge);
                ledger.CompleteSettlement();
                DayLocked = true;   // 缁撶畻瀹屾垚锛氶攣浣忔墦宸ヤ笌鍟嗗簵锛岀洿鍒拌繘鍏ユ鏃?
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

            if (debtCrushed)
            {
                debtCrushed = false;
                var result = FindAnyObjectByType<GameResultPanel>();
                if (result != null)
                {
                    result.ShowEnding(GameResultPanel.EndingKind.Bankruptcy, "被利息吃穿了……",
                        "结算日的利息已经超过你全部资产，贷款方收走了剩下的东西。\n" +
                        "借得快，还得更快。",
                        new Color(0.86f, 0.36f, 0.34f, 1f));
                }
            }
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

        /// <summary>
        /// I03：读档时同步日号与阶段。只改状态、不重放结算，
        /// 否则读档会把生活费再扣一次、把日初事件再触发一遍。
        /// </summary>
        public void RestoreDayState(int day, bool settled)
        {
            ledger.Restore(day, settled);
            DayLocked = settled;
            pendingPresentation = false;
            RefreshControls();
            NewDayStarted?.Invoke(CurrentDay);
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
                // 保留本局通过TT4增加的永久时间上限。
                clock.ResetDay(clock.DailyMax);
                cardBoard.ResetBoard();
                cardUI.RefreshForNewDay();
                ledger.CompleteNextDay();
                DayLocked = false;   // 鏂扮殑涓?澶╋細瑙ｉ櫎缁撶畻閿?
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

        //2.5下方此方法也有修改
        private void RefreshControls()
        {
            // 当天未结束时允许股票交易。
            if (tradingGroup)
                tradingGroup.interactable = CanAct;

            if (nextDayButton)
            {
                // 检查当前是否允许进入次日。
                bool canEnterNextDay =
                    isActiveAndEnabled && configured &&
                    ledger.Phase == IntegrationDayLedger.DayPhase.Settled &&
                    (!readers || !readers.IsReading);

                // 单按钮模式下，当天进行中也允许点击。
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