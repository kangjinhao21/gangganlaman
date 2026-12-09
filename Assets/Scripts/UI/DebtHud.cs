using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 债务面板（纯视图）：在场景里自己搭好 Text 和 Button，拖进下面的槽位即可。
/// 不生成任何 UI，所有显示与布局都能在 Unity 里调。
/// </summary>
public class DebtHud : MonoBehaviour
{
    [Header("场景引用（把 Hierarchy 里的对象拖进来）")]
    [SerializeField] private TMP_Text debtText;
    [SerializeField] private Button repayButton;
    [SerializeField] private TMP_Text repayButtonText;

    [Header("显示配置")]
    [SerializeField] private string debtFormat = "欠款 ¥{0:0.00}    距到期 {1} 天";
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
            Debug.LogError("[DebtHud] 场景里找不到 DebtController，请把它挂到 GameRoot 上。", this);
            enabled = false;
            return;
        }

        if (repayButton != null) repayButton.onClick.AddListener(RepayAll);
        if (repayButtonText != null) repayButtonText.text = repayLabel;

        debt.OnDebtChanged += Refresh;
        debt.OnBankrupt += HandleBankrupt;
        debt.OnVictory += HandleVictory;

        // 现金一变，还款按钮的可用状态就要重算，否则钱够了按钮还是灰的
        if (economy != null) economy.OnMoneyChanged += HandleMoneyChanged;
        if (TimeController.Instance != null) TimeController.Instance.DayStarted += HandleNewDay;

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

    private void OnDestroy()
    {
        if (debt == null) return;
        debt.OnDebtChanged -= Refresh;
        debt.OnBankrupt -= HandleBankrupt;
        debt.OnVictory -= HandleVictory;
        if (economy != null) economy.OnMoneyChanged -= HandleMoneyChanged;
        if (TimeController.Instance != null) TimeController.Instance.DayStarted -= HandleNewDay;
    }

    /// <summary>供外部（如还款按钮的回调）主动刷新。</summary>
    public void Refresh(decimal amount)
    {
        if (debtText == null) return;

        // ALL 长周期：欠款条优先显示当前阶段的资产校验目标
        if (Kurumi.Economy.CreditEconomy.Enabled)
        {
            int left = Kurumi.Economy.CreditEconomy.NextDeadlineDay - (debt != null ? debt.Day : 1);
            debtText.text = "校验目标 ¥" + Kurumi.Economy.CreditEconomy.NextTarget.ToString("N0") +
                "    距截止 " + Mathf.Max(0, left) + " 天";
            return;
        }

        if (debt != null && debt.IsBankrupt)
        {
            debtText.text = bankruptText;
        }
        else
        {
            int daysLeft = debt != null ? Mathf.Max(0, debt.DueDay - debt.Day) : 0;
            debtText.text = string.Format(debtFormat, amount, daysLeft);
        }

        // 有欠款就能点：钱不够时按现有现金部分还款，避免按钮直接变灰没有反馈
        if (repayButton != null)
            repayButton.interactable = debt != null && !debt.IsBankrupt && debt.Debt > 0m;
    }

    private void RepayAll()
    {
        if (debt == null || debt.IsBankrupt || debt.Debt <= 0m) return;

        decimal cash = economy != null ? economy.Money : 0m;
        if (cash <= 0m)
        {
            SettlementToast.Notify("现金不足，先卖点股票或结束当天吧。", false);
            return;
        }

        decimal pay = cash < debt.Debt ? cash : debt.Debt;
        if (debt.Repay(pay))
        {
            SettlementToast.Notify(pay < debt.Debt + pay
                ? "还款 " + Kurumi.UI.MoneyText.WithSymbol(pay)
                : "已全额还清", true);
        }
        Refresh(debt.Debt);
    }

    private void HandleBankrupt()
    {
        if (debtText != null) debtText.text = bankruptText;
        if (repayButton != null) repayButton.interactable = false;
    }
}
