using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Kurumi.Economy;

public class DebtHud : MonoBehaviour
{
    [Header("场景引用")]
    [SerializeField] private TMP_Text debtText;
    [SerializeField] private Button repayButton;
    [SerializeField] private TMP_Text repayButtonText;

    // 阶段资产校验入口按钮。
    [SerializeField] private GameObject stageCheckButton;

    [Header("显示配置")]
    [SerializeField]
    private string debtFormat =
        "欠款 ¥{0:0.00}    距到期 {1} 天";

    [SerializeField] private string bankruptText = "已破产";
    [SerializeField] private string repayLabel = "全额还款";

    private DebtController debt;
    private StockController economy;

    private void Start()
    {
        debt = FindAnyObjectByType<DebtController>();
        economy = StockController.Instance;

        if (debt == null)
        {
            Debug.LogError("[DebtHud] 缺少债务控制器。");
            enabled = false;
            return;
        }

        if (repayButton != null)
            repayButton.onClick.AddListener(RepayAll);

        if (repayButtonText != null)
            repayButtonText.text = repayLabel;

        debt.OnDebtChanged += Refresh;
        debt.OnBankrupt += HandleBankrupt;
        debt.OnVictory += HandleVictory;

        if (economy != null)
            economy.OnMoneyChanged += HandleMoneyChanged;

        if (TimeController.Instance != null)
            TimeController.Instance.DayStarted += HandleNewDay;

        Refresh(debt.Debt);
    }

    // 计算是否满足最后一周还款条件。
    public bool CanShowFinalRepayment()
    {
        if (debt == null ||
            economy == null ||
            economy.Stock == null ||
            debt.IsBankrupt ||
            debt.Debt <= 0m)
            return false;

        int daysLeft = debt.DueDay - debt.Day;

        // 包含到期当天，共七天。
        if (daysLeft < 0 || daysLeft > 6)
            return false;

        decimal assets = economy.Money +
            economy.Stock.has * economy.Stock.price;

        // 排除尚未偿还的贷款。
        var margin = MarginAccount.Instance;

        if (margin != null)
            assets -= margin.TotalDebt;

        return assets >= debt.Debt;
    }

    // 两个入口按钮互斥显示。
    private void RefreshButtonVisibility()
    {
        bool stageMode = CreditEconomy.Enabled;

        bool showRepay =
            !stageMode || CanShowFinalRepayment();

        bool available =
            debt != null &&
            !debt.IsBankrupt &&
            !debt.IsVictory;

        if (repayButton != null)
        {
            repayButton.gameObject.SetActive(
                available && showRepay);

            repayButton.interactable =
                available && debt.Debt > 0m;

            // 已具备还款能力时，把「全额还款」提到最上层，避免被其他按钮遮住。
            if (available && showRepay && CanShowFinalRepayment())
                repayButton.transform.SetAsLastSibling();
        }

        if (stageCheckButton != null)
        {
            stageCheckButton.SetActive(
                available && stageMode && !showRepay);
        }
    }

    // ALL IN 股价持续变化，因此需要实时判断。
    private void LateUpdate()
    {
        if (debt != null)
            Refresh(debt.Debt);
    }

    private void HandleNewDay()
    {
        Refresh(debt != null ? debt.Debt : 0m);
    }

    private void HandleMoneyChanged(decimal _)
    {
        Refresh(debt != null ? debt.Debt : 0m);
    }

    private void HandleVictory()
    {
        Refresh(0m);
    }

    public void Refresh(decimal amount)
    {
        RefreshButtonVisibility();

        if (debtText == null || debt == null)
            return;

        if (debt.IsBankrupt)
        {
            debtText.text = bankruptText;
            return;
        }

        // 未达到最终还款条件时显示阶段目标。
        if (CreditEconomy.Enabled &&
            !CanShowFinalRepayment())
        {
            int left = Mathf.Max(
                0,
                CreditEconomy.NextDeadlineDay - debt.Day);

            debtText.text =
                "校验目标 ¥" +
                CreditEconomy.NextTarget.ToString("N0") +
                "    距截止 " + left + " 天";

            return;
        }

        int daysLeft = Mathf.Max(
            0, debt.DueDay - debt.Day);

        debtText.text = string.Format(
            debtFormat, amount, daysLeft);
    }

    private void RepayAll()
    {
        if (debt == null ||
            debt.IsBankrupt ||
            debt.Debt <= 0m)
            return;

        decimal cash =
            economy != null ? economy.Money : 0m;

        // 长周期 ALL IN 仅允许满足条件后全额还款。
        if (CreditEconomy.Enabled)
        {
            if (!CanShowFinalRepayment())
                return;

            if (cash < debt.Debt)
            {
                SettlementToast.Notify(
                    "请先卖出股票，准备足够现金还款。",
                    false);

                return;
            }
        }

        if (cash <= 0m)
        {
            SettlementToast.Notify(
                "现金不足。", false);

            return;
        }

        decimal pay =
            cash < debt.Debt ? cash : debt.Debt;

        if (debt.Repay(pay))
        {
            SettlementToast.Notify(
                debt.Debt > 0m
                    ? "还款 " + Kurumi.UI.MoneyText.WithSymbol(pay)
                    : "已全额还清",
                true);
        }

        Refresh(debt.Debt);
    }

    private void HandleBankrupt()
    {
        Refresh(debt != null ? debt.Debt : 0m);
    }

    private void OnDestroy()
    {
        if (repayButton != null)
            repayButton.onClick.RemoveListener(RepayAll);

        if (debt == null)
            return;

        debt.OnDebtChanged -= Refresh;
        debt.OnBankrupt -= HandleBankrupt;
        debt.OnVictory -= HandleVictory;

        if (economy != null)
            economy.OnMoneyChanged -= HandleMoneyChanged;

        if (TimeController.Instance != null)
            TimeController.Instance.DayStarted -= HandleNewDay;
    }
}