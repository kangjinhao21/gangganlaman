using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Kurumi.Core;
using Kurumi.Economy;
using Kurumi.Save;

namespace Kurumi.UI
{
    /// <summary>ALL IN 长周期的阶段资产校验面板。</summary>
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
        private DebtController debt;
        private bool completedThisOpen;
        private string checkFeedback = "";

        private bool IsOpen => visibleRoot != null && visibleRoot.activeInHierarchy;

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

        private DebtController GetDebt()
        {
            if (debt == null) debt = FindAnyObjectByType<DebtController>();
            return debt;
        }

        private bool CanCheck()
        {
            if (!CreditEconomy.Enabled || SaveSystem.PendingRestore ||
                Time.timeScale <= 0f || GameSession.IsOver || GameResultPanel.AnyShown)
                return false;
            var controller = GetDebt();
            if (controller == null || !controller.CanRunStageCheck) return false;
            var gate = FindAnyObjectByType<AInteractionGate>();
            return gate == null || gate.CanAct;
        }

        public static void ShowPanel(Action onDone = null)
        {
            var panel = Instance;
            if (panel == null || !panel.CanCheck() || panel.IsOpen ||
                panel.visibleRoot == null) return;
            var gate = UnityEngine.Object.FindAnyObjectByType<AInteractionGate>();
            if (gate != null && gate.AnyWindowOpen) return;
            panel.onChecked = onDone;
            panel.completedThisOpen = false;
            panel.checkFeedback = "";
            if (panel.resultText != null) panel.resultText.text = "";
            panel.visibleRoot.SetActive(true);
            panel.Refresh();
        }

        private void Refresh()
        {
            bool ready = DebtController.TryGetNetAssets(out decimal asset);
            long target = CreditEconomy.NextTarget;
            int day = CreditEconomy.NextDeadlineDay;
            int ext = CreditEconomy.DeadlineExtension;
            bool ok = ready && asset >= target;
            if (titleText != null && titleText.text != "阶段资产校验")
                titleText.text = "阶段资产校验";
            if (bodyText != null)
            {
                string text = "目标资产：" + target.ToString("N0") +
                    "\n当前净资产（含可兑现杠杆权益，已扣贷款）：" +
                    (ready ? asset.ToString("N0") : "暂不可用") +
                    "\n截止日：第 " + day + " 天" +
                    (ext > 0 ? "（含道具延长 " + ext + " 天）" : string.Empty) +
                    "\n持有信用点：" + CreditEconomy.Credits +
                    "\n\n提前校验成功可获得：基础 " + CreditEconomy.RewardBase +
                    " + 提前天数 + 信用点利息（上限 " + CreditEconomy.EffectiveInterestCap + "）" +
                    "\n当前信用点利息：" + CreditEconomy.CurrentInterest;
                int remaining = CreditEconomy.DoubleInterestChecksRemaining;
                if (remaining > 0) text += "\n双倍利息剩余校验次数：" + remaining;

                if (completedThisOpen)
                    text += "\n\n本次校验已通过。以上为下一阶段数据，关闭后重新打开可继续校验。";
                else if (!ready)
                    text += "\n\n经济系统尚未就绪。";
                else
                    text += ok ? "\n\n当前资产已达标，可以直接校验。" :
                        "\n\n当前资产不足，继续赚钱吧。";

                if (!string.IsNullOrEmpty(checkFeedback)) text += "\n\n" + checkFeedback;
                if (bodyText.text != text) bodyText.text = text;
            }
            if (checkButton != null)
            {
                checkButton.interactable = !completedThisOpen && CanCheck() && ok;
                var label = checkButton.GetComponentInChildren<TMP_Text>();
                if (label != null && label.text != checkedButtonLabel) label.text = checkedButtonLabel;
            }
        }

        private void Update()
        {
            var controller = GetDebt();
            var gate = FindAnyObjectByType<AInteractionGate>();
            if (SaveSystem.PendingRestore || (gate != null && gate.IsRestoring))
            {
                if (IsOpen) Close();
                return;
            }
            if (controller != null && !controller.CanRunStageCheck)
            {
                if (IsOpen) Close();
                return;
            }
            if (!CanCheck()) return;

            // 同一窗口成功一次后不自动重置按钮；实时刷新资产及下一阶段信息。
            if (IsOpen) Refresh();

            var bridge = FindAnyObjectByType<Kurumi.Integration.GameBridge>();
            if (bridge == null || bridge.CurrentDay <= CreditEconomy.NextDeadlineDay) return;
            if (!DebtController.TryGetNetAssets(out decimal asset)) return;

            // 保留原有跨过截止日时的自动校验；成功后截止日推进，无需额外日号锁。
            if (asset >= CreditEconomy.NextTarget)
            {
                var result = CreditEconomy.RunCheck(asset, bridge.CurrentDay);
                if (result.passed)
                {
                    SettlementToast.Notify("阶段资产校验自动通过", true);
                    if (IsOpen)
                    {
                        completedThisOpen = true;
                        checkFeedback = result.Describe();
                        Refresh();
                        var callback = onChecked;
                        onChecked = null;
                        callback?.Invoke();
                    }
                }
                return;
            }
            Close();
            controller.ForceBankrupt();
        }

        public void CheckNow()
        {
            if (!IsOpen || completedThisOpen || !CanCheck()) return;
            var bridge = FindAnyObjectByType<Kurumi.Integration.GameBridge>();
            if (bridge == null || !DebtController.TryGetNetAssets(out decimal asset)) return;
            if (asset < CreditEconomy.NextTarget)
            {
                checkFeedback = "资产已经变化，当前未达标。";
                Refresh();
                return;
            }
            var result = CreditEconomy.RunCheck(asset, bridge.CurrentDay);
            checkFeedback = result.Describe();
            completedThisOpen = result.passed;
            Refresh();
            if (result.passed)
            {
                var callback = onChecked;
                onChecked = null;
                callback?.Invoke();
            }
        }

        public void Close()
        {
            if (visibleRoot != null) visibleRoot.SetActive(false);
            completedThisOpen = false;
            checkFeedback = "";
            onChecked = null;
        }
    }
}
