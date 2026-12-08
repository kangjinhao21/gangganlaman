using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Kurumi.UI
{
    /// <summary>杠杆详细说明：分页展示，跟新手教学同一套交互。</summary>
    public class LeverageHelpPanel : MonoBehaviour
    {
        private static LeverageHelpPanel instance;

        [SerializeField] private GameObject visibleRoot;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text bodyText;
        [SerializeField] private TMP_Text pageText;
        [SerializeField] private Button prevButton;
        [SerializeField] private Button nextButton;
        [SerializeField] private Button closeButton;

        [SerializeField, TextArea(3, 10)]
        private string[] pages =
        {
            "① 杠杆在做什么\n\n开仓时，系统把你的全部现金当保证金，按倍率借钱买入股票。\n倍率 10 就是「1 份自己的钱 + 9 份借来的钱」。\n仓位越大，价格波动对你自有资金的放大越明显。",
            "② 一次开仓的数字\n\n假设你有 1000 元，选 21 倍：\n持仓市值 = 1000 × 21 = 21000 元\n其中借入 = 21000 − 1000 = 20000 元\n自有资金（保证金）= 1000 元\n\n注意：借来的钱要付利息，也会在爆仓时被优先收回。",
            "③ 涨了会怎样\n\n还是 1000 元、21 倍（持仓 21000，借入 20000）：\n股价涨 5% → 持仓变 22050\n净资产 = 22050 − 20000 = 2050\n维持担保比例 = 2050 ÷ 1000 = 205%\n\n你只押了 1000，却赚到 1050。",
            "④ 跌了会怎样\n\n同样 1000 元、21 倍：\n股价跌 3% → 持仓 20370\n净资产 = 20370 − 20000 = 370\n比例 = 370 ÷ 1000 = 37% → 已经低于平仓线 30%，会被强平。\n\n跌 5% → 净资产 −50，本金全没还倒欠。",
            "⑤ 三条线\n\n维持担保比例 = 净资产 ÷ 开仓保证金\n\n70% 警戒：还能扛，但离强平不远\n50% 追保：建议减仓或补钱\n30% 平仓：系统强制卖出，损失锁定\n\n倍率越高，同样跌幅下比例掉得越快：\n10 倍跌 7% 才到 30%，100 倍跌 0.7% 就到了。",
            "⑥ 什么时候用\n\n· 有把握、且能承受本金全损时再用高倍率\n· 倍率不是越高越好，先算清楚能扛几个点\n· 开仓后倍率不能改，想调整要先平仓\n· 被强平后返还的是扣完负债的剩余，可能为 0",
        };

        private int index;

        private void Awake()
        {
            instance = this;
            if (visibleRoot == null) visibleRoot = gameObject;

            if (prevButton != null) { prevButton.onClick.RemoveAllListeners(); prevButton.onClick.AddListener(() => Step(-1)); }
            if (nextButton != null) { nextButton.onClick.RemoveAllListeners(); nextButton.onClick.AddListener(() => Step(1)); }
            if (closeButton != null) { closeButton.onClick.RemoveAllListeners(); closeButton.onClick.AddListener(Close); }

            if (visibleRoot != null) visibleRoot.SetActive(false);
        }

        public static void ShowPanel()
        {
            if (instance == null) return;
            if (instance.visibleRoot != null) instance.visibleRoot.SetActive(true);
            instance.index = 0;
            instance.Render();
        }

        private void Step(int delta)
        {
            index = Mathf.Clamp(index + delta, 0, Mathf.Max(0, pages.Length - 1));
            Render();
        }

        private void Close()
        {
            if (visibleRoot != null) visibleRoot.SetActive(false);
        }

        private void Render()
        {
            if (pages == null || pages.Length == 0) return;
            if (index < 0) index = 0;
            if (index >= pages.Length) index = pages.Length - 1;

            if (titleText != null) titleText.text = "杠杆说明";
            if (bodyText != null) bodyText.text = pages[index];
            if (pageText != null) pageText.text = (index + 1) + " / " + pages.Length;
            if (prevButton != null) prevButton.interactable = index > 0;
            if (nextButton != null) nextButton.interactable = index < pages.Length - 1;
        }
    }
}
