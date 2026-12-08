using Kurumi.Economy;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Kurumi.UI
{
    /// <summary>杠杆界面：倍率 1~100、保证金、维持担保比例、收益与强平线。</summary>
    public class LeveragePanel : MonoBehaviour
    {
        private static LeveragePanel instance;

        [SerializeField] private GameObject visibleRoot;
        [SerializeField] private TMP_Text moneyText;
        [SerializeField] private TMP_Text multiplierText;
        [SerializeField] private TMP_Text overviewText;
        [SerializeField] private TMP_Text ratioText;
        [SerializeField] private TMP_Text tipText;
        [SerializeField] private Button minusButton;
        [SerializeField] private Button plusButton;
        [SerializeField] private Button openButton;
        [SerializeField] private Button closeButton;
        [SerializeField] private Button exitButton;

        private void Awake()
        {
            instance = this;
            if (visibleRoot == null) visibleRoot = gameObject;
            visibleRoot.SetActive(false);

            Hook(minusButton, () => Step(-10));
            Hook(plusButton, () => Step(10));
            Hook(openButton, Open);
            Hook(closeButton, ClosePosition);
            Hook(exitButton, Close);

            if (openButton != null)
            {
                var label = openButton.GetComponentInChildren<TMP_Text>();
                if (label != null) label.text = "开仓";
            }
            if (closeButton != null)
            {
                var label = closeButton.GetComponentInChildren<TMP_Text>();
                if (label != null) label.text = "平仓";
            }
        }

        private static void Hook(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button == null) return;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(action);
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

        private void Step(int delta)
        {
            var acc = MarginAccount.Instance;
            if (acc == null) return;
            if (acc.LeverOpen)
            {
                if (tipText != null) tipText.text = "持仓中不能改倍率，先平仓。";
                return;
            }
            acc.Multiplier = acc.Multiplier + delta;
            Refresh();
        }

        private void Open()
        {
            var acc = MarginAccount.Instance;
            if (acc == null || StockController.Instance == null) return;

            decimal margin = StockController.Instance.Money;
            if (!acc.OpenLeverage(margin, out string reason))
            {
                if (tipText != null) tipText.text = reason;
                return;
            }
            if (tipText != null) tipText.text = "已开仓，" + acc.Multiplier + " 倍杠杆。";
            Refresh();
        }

        private void ClosePosition()
        {
            var acc = MarginAccount.Instance;
            if (acc == null) return;
            if (!acc.LeverOpen)
            {
                if (tipText != null) tipText.text = "当前没有持仓。";
                return;
            }
            decimal payout = acc.CloseLeverage();
            if (tipText != null) tipText.text = "已平仓，返还 ¥" + payout.ToString("0.00") + "。";
            Refresh();
        }

        private void Close()
        {
            if (visibleRoot != null) visibleRoot.SetActive(false);
        }

        private void Refresh()
        {
            var acc = MarginAccount.Instance;
            if (acc == null) return;

            if (moneyText != null && StockController.Instance != null)
                moneyText.text = "现金 ¥" + StockController.Instance.Money.ToString("0.00") +
                                 "　|　负债 ¥" + (acc.TotalDebt + acc.BorrowedCapital).ToString("0.00");

            if (multiplierText != null)
                multiplierText.text = acc.Multiplier + "x";

            if (overviewText != null)
            {
                decimal price = StockController.Instance != null && StockController.Instance.Stock != null
                    ? StockController.Instance.Stock.price
                    : 0m;
                overviewText.text =
                    "保证金 ¥" + acc.MarginCash.ToString("0.00") + "\n" +
                    "借入 ¥" + acc.BorrowedCapital.ToString("0.00") + "\n" +
                    "持仓 " + acc.LeverShares + " 股 × ¥" + price.ToString("0.00") + "\n" +
                    "净资产 ¥" + acc.Equity.ToString("0.00");
            }

            if (ratioText != null)
            {
                decimal ratio = acc.LeverOpen ? acc.Ratio : 0m;
                string state = "未开仓";
                if (acc.LeverOpen)
                {
                    if (ratio >= (decimal)acc.WarnRatio) state = "安全";
                    else if (ratio >= (decimal)acc.CallRatio) state = "警戒";
                    else if (ratio >= (decimal)acc.LiquidationRatio) state = "追保";
                    else state = "爆仓";
                }

                ratioText.text = "维持担保比例 " + (acc.LeverOpen ? (ratio * 100m).ToString("0") + "%" : "—") + "（" + state + "）\n" +
                                 "警戒线 " + (acc.WarnRatio * 100f).ToString("0") + "%　追保线 " + (acc.CallRatio * 100f).ToString("0") +
                                 "%　平仓线 " + (acc.LiquidationRatio * 100f).ToString("0") + "%";
            }

            if (tipText != null)
                tipText.text = "倍率上限 " + acc.MaxMultiplier + "x。开仓用全部现金做保证金，" +
                               "维持担保比例跌破平仓线会被强制平仓。";
        }
    }
}
