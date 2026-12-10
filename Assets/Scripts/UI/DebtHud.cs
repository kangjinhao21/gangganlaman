using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Kurumi.Core;
using Kurumi.Economy;

public class DebtHud : MonoBehaviour
{
    [Header("场景引用")]
    [SerializeField] private TMP_Text debtText;
    [SerializeField] private Button repayButton;
    [SerializeField] private TMP_Text repayButtonText;
    [SerializeField] private GameObject stageCheckButton;

    [Header("显示配置")]
    [SerializeField] private string debtFormat = "欠款 ¥{0:0.00}    距到期 {1} 天";
    [SerializeField] private string bankruptText = "已破产";
    [SerializeField] private string repayLabel = "全额还款";

    private DebtController debt;
    private StockController economy;
    private TimeController clock;

    private void Start()
    {
        debt = FindAnyObjectByType<DebtController>();
        economy = StockController.Instance;
        clock = TimeController.Instance;
        if (debt == null)
        {
            Debug.LogError("[DebtHud] 缺少债务控制器。");
            enabled = false;
            return;
        }
        if (repayButton != null) repayButton.onClick.AddListener(RepayAll);
        if (repayButtonText != null) repayButtonText.text = repayLabel;
        debt.OnDebtChanged += Refresh;
        debt.OnBankrupt += HandleBankrupt;
        debt.OnVictory += HandleVictory;
        if (economy != null) economy.OnMoneyChanged += HandleMoneyChanged;
        if (clock != null) clock.DayStarted += HandleNewDay;
        Refresh(debt.Debt);
    }

    public bool CanShowFinalRepayment()
    {
        return debt != null && debt.CanEnterFinalRepayment();
    }

    private void RefreshButtonVisibility()
    {
        bool available = debt != null && !debt.IsBankrupt && !debt.IsVictory &&
            !GameSession.IsOver && !GameResultPanel.AnyShown;
        bool showRepay = available && debt.Debt > 0m &&
            (!CreditEconomy.Enabled || debt.CanEnterFinalRepayment());
        bool showStage = available && debt.CanRunStageCheck;

        if (repayButton != null)
        {
            if (repayButton.gameObject.activeSelf != showRepay)
                repayButton.gameObject.SetActive(showRepay);
            repayButton.interactable = showRepay;
            if (showRepay && CreditEconomy.Enabled &&
                repayButton.transform.GetSiblingIndex() !=
                    repayButton.transform.parent.childCount - 1)
                repayButton.transform.SetAsLastSibling();
        }
        if (stageCheckButton != null && stageCheckButton.activeSelf != showStage)
            stageCheckButton.SetActive(showStage);
    }

    private void LateUpdate()
    {
        if (debt != null) Refresh(debt.Debt);
    }

    private void HandleNewDay() => Refresh(debt != null ? debt.Debt : 0m);
    private void HandleMoneyChanged(decimal _) => Refresh(debt != null ? debt.Debt : 0m);
    private void HandleVictory() => Refresh(0m);
    private void HandleBankrupt() => Refresh(debt != null ? debt.Debt : 0m);

    public void Refresh(decimal amount)
    {
        RefreshButtonVisibility();
        if (debtText == null || debt == null) return;

        string text;
        if (debt.IsBankrupt)
            text = bankruptText;
        else if (debt.IsVictory)
            text = "债务已全部结清";
        else if (debt.Debt <= 0m && debt.HasOutstandingFinancing)
            text = "主债务已还清，请结清贷款并平仓";
        else if (debt.CanRunStageCheck)
        {
            int left = Mathf.Max(0, CreditEconomy.NextDeadlineDay - debt.Day);
            text = "校验目标 ¥" + CreditEconomy.NextTarget.ToString("N0") +
                "    距截止 " + left + " 天";
        }
        else
        {
            int daysLeft = Mathf.Max(0, debt.DueDay - debt.Day);
            text = string.Format(debtFormat, amount, daysLeft);
        }
        if (debtText.text != text) debtText.text = text;
    }

    private void RepayAll()
    {
        if (debt == null || economy == null || debt.IsBankrupt ||
            debt.IsVictory || debt.Debt <= 0m) return;
        if (!debt.CanEnterFinalRepayment()) return;

        decimal cash = economy.Money;
        if (CreditEconomy.Enabled && cash < debt.Debt)
        {
            SettlementToast.Notify("请先卖出股票或平仓，准备足够现金还款。", false);
            return;
        }
        if (cash <= 0m)
        {
            SettlementToast.Notify("现金不足。", false);
            return;
        }
        decimal pay = System.Math.Min(cash, debt.Debt);
        if (debt.Repay(pay))
        {
            SettlementToast.Notify(
                debt.Debt > 0m ? "还款 " + Kurumi.UI.MoneyText.WithSymbol(pay) :
                debt.HasOutstandingFinancing ? "主债务已还清，请结清贷款并平仓" : "已全额还清",
                true);
        }
        Refresh(debt.Debt);
    }

    private void OnDestroy()
    {
        if (repayButton != null) repayButton.onClick.RemoveListener(RepayAll);
        if (debt != null)
        {
            debt.OnDebtChanged -= Refresh;
            debt.OnBankrupt -= HandleBankrupt;
            debt.OnVictory -= HandleVictory;
        }
        if (economy != null) economy.OnMoneyChanged -= HandleMoneyChanged;
        if (clock != null) clock.DayStarted -= HandleNewDay;
    }
}
