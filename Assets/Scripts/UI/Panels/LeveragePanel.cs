using Kurumi.Economy;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Kurumi.UI
{
    /// <summary>杠杆面板：倍率、开仓/平仓、维持担保比例与强平提示。</summary>
    public class LeveragePanel : MonoBehaviour
    {
        private static LeveragePanel instance;

        [SerializeField] private GameObject visibleRoot;
        [SerializeField] private TMP_Text moneyText;
        [SerializeField] private TMP_Text multiplierText;
        [SerializeField] private TMP_Text overviewText;
        [SerializeField] private TMP_Text ratioText;
        [SerializeField] private TMP_Text tipText;
        [SerializeField] private TMP_Text helpText;
        [SerializeField] private TMP_InputField multiplierInput;
        [SerializeField] private Button minusButton;
        [SerializeField] private Button plusButton;
        [SerializeField] private Button openButton;
        [SerializeField] private Button closeButton;
        [SerializeField] private Button exitButton;
        [SerializeField] private Button detailButton;

        private void Awake()
        {
            instance = this;
            if (visibleRoot == null) visibleRoot = gameObject;

            Hook(minusButton, () => Step(-10));
            Hook(plusButton, () => Step(10));
            Hook(openButton, Open);
            Hook(closeButton, ClosePosition);
            Hook(exitButton, Close);
            Hook(detailButton, LeverageHelpPanel.ShowPanel);

            if (multiplierInput != null)
            {
                multiplierInput.onEndEdit.AddListener(ApplyMultiplierInput);
                multiplierInput.onSubmit.AddListener(ApplyMultiplierInput);
            }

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
            if (instance.visibleRoot != null) instance.visibleRoot.SetActive(true);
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

        private void ApplyMultiplierInput(string raw)
        {
            var acc = MarginAccount.Instance;
            if (acc == null) return;

            if (!int.TryParse(raw, out int value))
            {
                if (multiplierInput != null) multiplierInput.text = acc.Multiplier.ToString();
                return;
            }

            if (acc.LeverOpen)
            {
                if (tipText != null) tipText.text = "持仓中不能改倍率，先平仓。";
                if (multiplierInput != null) multiplierInput.text = acc.Multiplier.ToString();
                return;
            }

            acc.Multiplier = Mathf.Clamp(value, 1, acc.MaxMultiplier);
            if (multiplierInput != null) multiplierInput.text = acc.Multiplier.ToString();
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
            if (tipText != null) tipText.text = "已平仓，返还 " + MoneyText.WithSymbol(payout) + "。";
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
                moneyText.text = "现金 " + MoneyText.WithSymbol(StockController.Instance.Money) +
                                 "　|　负债 " + MoneyText.WithSymbol(acc.TotalDebt + acc.BorrowedCapital);

            if (multiplierText != null)
                multiplierText.text = acc.Multiplier + "x";

            if (multiplierInput != null && !multiplierInput.isFocused)
                multiplierInput.text = acc.Multiplier.ToString();

            decimal price = StockController.Instance != null && StockController.Instance.Stock != null
                ? StockController.Instance.Stock.price : 0m;

            if (overviewText != null)
            {
                overviewText.text =
                    "保证金 " + MoneyText.WithSymbol(acc.MarginCash) + "\n" +
                    "借入 " + MoneyText.WithSymbol(acc.BorrowedCapital) + "\n" +
                    "持仓 " + acc.LeverShares + " 股 × ¥" + price.ToString("0.00") + "\n" +
                    "净资产 " + MoneyText.WithSymbol(acc.Equity);
            }

            if (ratioText != null)
            {
                decimal ratio = acc.Ratio;
                string state = "—";
                if (acc.LeverOpen)
                {
                    if (ratio >= (decimal)acc.WarnRatio) state = "安全";
                    else if (ratio >= (decimal)acc.CallRatio) state = "警戒";
                    else if (ratio >= (decimal)acc.LiquidationRatio) state = "追保";
                    else state = "爆仓";
                }

                ratioText.text = "维持担保比例 " + (acc.LeverOpen ? (ratio * 100m).ToString("0") + "%" : "—") +
                                 "（" + state + "）\n" +
                                 "警戒线 " + (acc.WarnRatio * 100f).ToString("0") + "%　追保线 " +
                                 (acc.CallRatio * 100f).ToString("0") + "%　平仓线 " +
                                 (acc.LiquidationRatio * 100f).ToString("0") + "%";
            }

            if (tipText != null)
                tipText.text = "倍率上限 " + acc.MaxMultiplier + "x，每次点击 ±10，也可以直接输入。";

            if (helpText != null)
                helpText.text =
                    "说明：开仓会把全部现金当保证金，按所选倍率借钱买入。\n" +
                    "维持担保比例 = 净资产 ÷ 开仓保证金（100% 表示保证金没亏）。\n" +
                    "低于 " + (acc.WarnRatio * 100f).ToString("0") + "% 进入警戒，低于 " +
                    (acc.CallRatio * 100f).ToString("0") + "% 需要追保，低于 " +
                    (acc.LiquidationRatio * 100f).ToString("0") + "% 会被强制平仓（爆仓）。\n" +
                    "倍率越高，价格波动对保证金的影响越大。";
        }
    }
}
