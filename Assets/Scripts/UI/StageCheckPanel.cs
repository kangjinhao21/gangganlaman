using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Kurumi.UI
{
    /// <summary>ALL 长周期模式的阶段资产校验面板。</summary>
    public sealed class StageCheckPanel : MonoBehaviour
    {
        public static StageCheckPanel Instance { get; private set; }

        [Header("显示")]
        [SerializeField] private GameObject visibleRoot;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text bodyText;
        [SerializeField] private TMP_Text resultText;
        [SerializeField] private Button checkButton;
        [SerializeField] private Button closeButton;
        [SerializeField] private GameObject entryButton;

        [Header("文案")]
        [SerializeField] private string checkedButtonLabel = "校验";
        private Action onChecked;

        private void Awake()
        {
            Instance = this;
            if (visibleRoot != null) visibleRoot.SetActive(false);
            if (checkButton != null)
            {
                checkButton.onClick.RemoveAllListeners();
                checkButton.onClick.AddListener(CheckNow);
            }
            if (closeButton != null)
            {
                closeButton.onClick.RemoveAllListeners();
                closeButton.onClick.AddListener(Close);
            }
            if (entryButton != null)
            {
                var btn = entryButton.GetComponent<Button>();
                if (btn != null)
                {
                    btn.onClick.RemoveAllListeners();
                    btn.onClick.AddListener(() => ShowPanel(null));
                }
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private static bool CanCheck()
        {
            if (!Kurumi.Economy.CreditEconomy.Enabled || Kurumi.Save.SaveSystem.PendingRestore ||
                Time.timeScale <= 0f || GameResultPanel.AnyShown) return false;
            var gate = UnityEngine.Object.FindAnyObjectByType<AInteractionGate>();
            return gate == null || (!gate.IsRestoring && !gate.IsGameOver);
        }

        public static void ShowPanel(Action onDone = null)
        {
            if (Instance == null || !CanCheck()) return;
            Instance.onChecked = onDone;
            Instance.Refresh();
            if (Instance.visibleRoot != null) Instance.visibleRoot.SetActive(true);
        }

        private void Refresh()
        {
            decimal asset = CurrentAsset();
            long target = Kurumi.Economy.CreditEconomy.NextTarget;
            int day = Kurumi.Economy.CreditEconomy.NextDeadlineDay;
            int ext = Kurumi.Economy.CreditEconomy.DeadlineExtension;
            bool ok = asset >= target;
            if (titleText != null) titleText.text = "阶段资产校验";
            if (bodyText != null)
            {
                bodyText.text =
                    "目标资产：" + target.ToString("N0") +
                    "\n当前总资产（不含借贷）：" + asset.ToString("N0") +
                    "\n截止日：第 " + day + " 天" +
                    (ext > 0 ? "（含道具延长 " + ext + " 天）" : string.Empty) +
                    "\n持有信用点：" + Kurumi.Economy.CreditEconomy.Credits +
                    "\n\n提前校验成功可获得：基础 " + Kurumi.Economy.CreditEconomy.RewardBase +
                    " + 提前天数 + 信用点利息（上限 " +
                    Kurumi.Economy.CreditEconomy.EffectiveInterestCap + "）";
                bodyText.text +=
    "\n当前信用点利息：" +
    Kurumi.Economy.CreditEconomy.CurrentInterest;

                int remaining =
                    Kurumi.Economy.CreditEconomy
                        .DoubleInterestChecksRemaining;

                if (remaining > 0)
                {
                    bodyText.text +=
                        "\n双倍利息剩余校验次数：" +
                        remaining;
                }
                bodyText.text += ok ? "\n\n当前资产已达标，可以直接校验。" : "\n\n当前资产不足，继续赚钱吧。";
            }
            if (checkButton != null)
            {
                checkButton.interactable = ok;
                var label = checkButton.GetComponentInChildren<TMP_Text>();
                if (label != null) label.text = checkedButtonLabel;
            }
        }

        private int lastAutoDay = -1;

        private void Update()
        {
            // 等待读档初始化和事务结束后，再检查截止日。
            if (!CanCheck()) return;
            var hud = UnityEngine.Object
    .FindAnyObjectByType<DebtHud>();

            if (hud != null &&
                hud.CanShowFinalRepayment())
                return;
            var bridge = UnityEngine.Object.FindAnyObjectByType<Kurumi.Integration.GameBridge>();
            if (bridge == null) return;
            int day = bridge.CurrentDay;
            int deadline = Kurumi.Economy.CreditEconomy.NextDeadlineDay;
            if (day <= deadline || day == lastAutoDay) return;
            lastAutoDay = day;

            // 截止日硬判定：达标自动通过，不达标直接结束本局。
            if (CurrentAsset() >= Kurumi.Economy.CreditEconomy.NextTarget)
            {
                AutoPass();
                return;
            }

            var debt = UnityEngine.Object
                .FindAnyObjectByType<DebtController>();
            if (debt != null)
                debt.ForceBankrupt();
            else
                ShowPanel(null);
        }

        private void AutoPass()
        {
            var bridge = UnityEngine.Object
                .FindAnyObjectByType<Kurumi.Integration.GameBridge>();
            int day = bridge != null ? bridge.CurrentDay : 1;
            Kurumi.Economy.CreditEconomy.RunCheck(CurrentAsset(), day);
        }

        private static decimal CurrentAsset()
        {
            var stock = UnityEngine.Object.FindAnyObjectByType<StockController>();
            if (stock == null || stock.Stock == null) return 0m;
            decimal asset = stock.Money + stock.Stock.has * stock.Stock.price;
            var margin = UnityEngine.Object.FindAnyObjectByType<Kurumi.Economy.MarginAccount>();
            if (margin != null) asset -= margin.TotalDebt;
            return asset;
        }

        public void CheckNow()
        {
            if (!CanCheck()) return;
            var bridge = UnityEngine.Object.FindAnyObjectByType<Kurumi.Integration.GameBridge>();
            int day = bridge != null ? bridge.CurrentDay : 1;
            var result = Kurumi.Economy.CreditEconomy.RunCheck(CurrentAsset(), day);
            if (bodyText != null) bodyText.text += "\n\n" + result.Describe();
            if (checkButton != null) checkButton.interactable = false;
            var cb = onChecked;
            onChecked = null;
            cb?.Invoke();
        }

        public void Close()
        {
            if (visibleRoot != null)
                visibleRoot.SetActive(false);
        }
    }
}
