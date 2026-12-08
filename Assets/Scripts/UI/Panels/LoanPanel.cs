using Kurumi.Economy;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Kurumi.UI
{
    /// <summary>贷款界面：普通贷款 / 高利贷，显示额度、日息、当前欠款与失败线说明。</summary>
    public class LoanPanel : MonoBehaviour
    {
        private static LoanPanel instance;

        [SerializeField] private GameObject visibleRoot;
        [SerializeField] private TMP_Text moneyText;
        [SerializeField] private TMP_Text normalText;
        [SerializeField] private TMP_Text usuryText;
        [SerializeField] private TMP_Text tipText;
        [SerializeField] private Button normalBorrowButton;
        [SerializeField] private Button usuryBorrowButton;
        [SerializeField] private TMP_InputField amountInput;
        [SerializeField] private Button repayButton;
        [SerializeField] private Button closeButton;

        private void Awake()
        {
            instance = this;
            if (visibleRoot == null) visibleRoot = gameObject;
            visibleRoot.SetActive(false);

            if (closeButton != null)
            {
                closeButton.onClick.RemoveAllListeners();
                closeButton.onClick.AddListener(Close);
            }
            if (normalBorrowButton != null)
            {
                normalBorrowButton.onClick.RemoveAllListeners();
                normalBorrowButton.onClick.AddListener(() => Borrow(MarginAccount.LoanKind.Normal));
            }
            if (usuryBorrowButton != null)
            {
                usuryBorrowButton.onClick.RemoveAllListeners();
                usuryBorrowButton.onClick.AddListener(() => Borrow(MarginAccount.LoanKind.Usury));
            }
            if (repayButton != null)
            {
                repayButton.onClick.RemoveAllListeners();
                repayButton.onClick.AddListener(RepayAll);
            }
        }

        private void OnEnable()
        {
            if (MarginAccount.Instance != null) MarginAccount.Instance.OnChanged += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            if (MarginAccount.Instance != null) MarginAccount.Instance.OnChanged -= Refresh;
        }

        public static void ShowPanel()
        {
            if (instance == null) return;
            instance.visibleRoot.SetActive(true);
            instance.Refresh();
        }

        private void Close()
        {
            if (visibleRoot != null) visibleRoot.SetActive(false);
        }

        private void Borrow(MarginAccount.LoanKind kind)
        {
            if (MarginAccount.Instance == null) return;

            decimal want = 500m;
            if (amountInput != null && !string.IsNullOrWhiteSpace(amountInput.text))
            {
                if (!decimal.TryParse(amountInput.text, out want) || want <= 0m)
                {
                    if (tipText != null) tipText.text = "金额看不懂，重新输入一次。";
                    return;
                }
            }
            if (!MarginAccount.Instance.CanBorrow(kind, want, out string reason))
            {
                if (tipText != null) tipText.text = reason;
                return;
            }

            MarginAccount.Instance.Borrow(kind, want);
            if (tipText != null)
                tipText.text = "已借入 " + want.ToString("0") + " 元，记得在结算前还上。";
        }

        private void RepayAll()
        {
            if (MarginAccount.Instance == null || StockController.Instance == null) return;

            decimal pay = System.Math.Min(StockController.Instance.Money, MarginAccount.Instance.TotalDebt);
            if (pay <= 0m)
            {
                if (tipText != null) tipText.text = "没有可还的钱或没有负债。";
                return;
            }

            decimal left = pay;
            left -= RepayPart(MarginAccount.LoanKind.Normal, left);
            left -= RepayPart(MarginAccount.LoanKind.Usury, left);

            if (tipText != null) tipText.text = "已还款 " + pay.ToString("0.00") + " 元。";
            Refresh();
        }

        private decimal RepayPart(MarginAccount.LoanKind kind, decimal amount)
        {
            var acc = MarginAccount.Instance;
            decimal before = acc.LoanDebt(kind);
            if (before <= 0m || amount <= 0m) return 0m;
            acc.Repay(kind, amount);
            return System.Math.Min(before, amount);
        }

        private void Refresh()
        {
            var acc = MarginAccount.Instance;
            if (acc == null) return;

            if (moneyText != null && StockController.Instance != null)
                moneyText.text = "现金 " + MoneyText.WithSymbol(StockController.Instance.Money) +
                                 "　|　总负债 " + MoneyText.WithSymbol(acc.TotalDebt);

            if (normalText != null)
                normalText.text = acc.NormalLoan.name + "\n额度 " + MoneyText.WithSymbol(acc.LoanLimit(MarginAccount.LoanKind.Normal)) +
                                  "　日息 " + (acc.NormalLoan.dailyRate * 100f).ToString("0") + "%" +
                                  "　当前欠 " + MoneyText.WithSymbol(acc.NormalDebt);

            if (usuryText != null)
                usuryText.text = acc.UsuryLoan.name + "\n额度 " + MoneyText.WithSymbol(acc.LoanLimit(MarginAccount.LoanKind.Usury)) +
                                 "　日息 " + (acc.UsuryLoan.dailyRate * 100f).ToString("0") + "%" +
                                 "　当前欠 " + MoneyText.WithSymbol(acc.UsuryDebt);

            if (tipText != null)
                tipText.text = "额度按贷前本金算：普通 ×100%，高利贷 ×1000%。" +
                               "合计可借 " + MoneyText.WithSymbol(acc.LoanLimit(MarginAccount.LoanKind.Normal) + acc.LoanLimit(MarginAccount.LoanKind.Usury)) +
                               "。每天结算会收利息；当负债超过你全部资产时，视为失败。";
        }
    }
}
