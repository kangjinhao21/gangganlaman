using Kurumi.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Kurumi.UI
{
    /// <summary>
    /// 「小久的状态」面板：点右下角立绘打开。
    /// 左半边显示当前生效中的东西（涨跌概率、待生效道具、加成），右半边是道具使用历史，点一条看详情。
    /// </summary>
    public class CharacterStatsPanel : MonoBehaviour
    {
        private static CharacterStatsPanel instance;

        private TextMeshProUGUI statusText;
        private TextMeshProUGUI detailText;
        private RectTransform content;
        private bool subscribed;

        public static void Show()
        {
            if (instance == null)
            {
                var go = new GameObject("CharacterStatsPanel", typeof(RectTransform));
                instance = go.AddComponent<CharacterStatsPanel>();
            }
            instance.gameObject.SetActive(true);
            instance.Build();
            instance.Refresh();
        }

        private void Build()
        {
            for (int i = transform.childCount - 1; i >= 0; i--) Destroy(transform.GetChild(i).gameObject);

            var canvas = Object.FindAnyObjectByType<Canvas>();
            transform.SetParent(canvas != null ? canvas.transform : null, false);
            var root = (RectTransform)transform;
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;
            root.SetAsLastSibling();

            var block = UiKit.Node("遮罩", transform);
            block.anchorMin = Vector2.zero;
            block.anchorMax = Vector2.one;
            block.offsetMin = Vector2.zero;
            block.offsetMax = Vector2.zero;
            var blockImage = block.gameObject.AddComponent<Image>();
            blockImage.color = new Color(0f, 0f, 0f, 0.55f);

            var window = UiKit.PanelImage(transform, "窗口", new Vector2(1000f, 600f), Color.white);
            window.rectTransform.anchoredPosition = Vector2.zero;

            var title = UiKit.Text(window.transform, "标题", "小久的状态", 38f, new Color(0.35f, 0.20f, 0.14f, 1f));
            title.rectTransform.sizeDelta = new Vector2(700f, 50f);
            title.rectTransform.anchoredPosition = new Vector2(0f, 245f);

            // 左：状态
            statusText = UiKit.Text(window.transform, "状态", "", 20f, new Color(0.28f, 0.16f, 0.12f, 1f),
                                    TextAlignmentOptions.TopLeft);
            statusText.rectTransform.sizeDelta = new Vector2(450f, 400f);
            statusText.rectTransform.anchoredPosition = new Vector2(-245f, -25f);

            // 右：历史列表（ScrollRect）
            var listRoot = UiKit.PanelImage(window.transform, "历史", new Vector2(430f, 300f), new Color(1f, 1f, 1f, 0.35f));
            listRoot.rectTransform.anchoredPosition = new Vector2(245f, 55f);

            var scroll = listRoot.gameObject.AddComponent<ScrollRect>();
            var viewport = UiKit.Node("Viewport", listRoot.transform);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(10f, 10f);
            viewport.offsetMax = new Vector2(-10f, -10f);
            var viewportImage = viewport.gameObject.AddComponent<Image>();
            viewportImage.color = new Color(1f, 1f, 1f, 0.01f);
            viewport.gameObject.AddComponent<RectMask2D>();

            content = UiKit.Node("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(0f, 0f);

            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 6f;
            layout.childForceExpandHeight = false;
            layout.childForceExpandWidth = true;
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;

            // 右下：详情
            detailText = UiKit.Text(window.transform, "详情", "点上面的记录看详情", 18f, new Color(0.30f, 0.18f, 0.14f, 1f),
                                    TextAlignmentOptions.TopLeft);
            detailText.rectTransform.sizeDelta = new Vector2(430f, 130f);
            detailText.rectTransform.anchoredPosition = new Vector2(245f, -145f);

            var close = UiKit.Plate(window.transform, "关闭", "关闭", new Vector2(180f, 44f), new Color(0.32f, 0.18f, 0.12f, 1f), 22f);
            ((RectTransform)close.transform).anchoredPosition = new Vector2(0f, -258f);
            close.onClick.AddListener(() => gameObject.SetActive(false));

            if (!subscribed)
            {
                ItemUsageLog.Changed += RefreshList;
                subscribed = true;
            }
        }

        private void Refresh()
        {
            RefreshStatus();
            RefreshList();
        }

        private void RefreshStatus()
        {
            if (statusText == null) return;

            var sb = new System.Text.StringBuilder();

            var market = Object.FindAnyObjectByType<MarketEventController>();
            if (market != null)
            {
                sb.AppendLine("<b>股票翻牌</b>");
                sb.AppendLine("  上涨概率 " + market.baseUpChance.ToString("0") + "%，涨幅 "
                              + market.upRange.x.ToString("0") + "–" + market.upRange.y.ToString("0") + "%");
                sb.AppendLine("  下跌概率 " + (100f - market.baseUpChance).ToString("0") + "%，跌幅 "
                              + market.downRange.x.ToString("0") + "–" + market.downRange.y.ToString("0") + "%");
                sb.AppendLine("  翻牌时额外事件概率 " + market.insertChance.ToString("0") + "%");
                sb.AppendLine();
            }

            var clock = Object.FindAnyObjectByType<TimeController>();
            if (clock != null)
            {
                sb.AppendLine("<b>时间</b>");
                sb.AppendLine("  剩余 " + clock.Remaining + "/" + clock.DailyMax + " 格");
                sb.AppendLine();
            }

            var stock = Object.FindAnyObjectByType<StockController>();
            if (stock != null)
            {
                sb.AppendLine("<b>资产</b>");
                sb.AppendLine("  现金 ¥" + stock.Money.ToString("0.00") + "，持股 " + stock.Stock.has + " 股");
                sb.AppendLine();
            }

            var debt = Object.FindAnyObjectByType<DebtController>();
            if (debt != null)
            {
                sb.AppendLine("  欠款 ¥" + debt.Debt.ToString("0.00") + "，距到期 " + (debt.DueDay - debt.Day) + " 天");
                sb.AppendLine();
            }

            sb.AppendLine("<b>已经用了、正在等生效</b>");
            var resolver = Object.FindAnyObjectByType<InvestmentItemResolver>();
            if (resolver != null && resolver.HasPending)
                sb.AppendLine("  " + resolver.PendingName + "（下一次翻牌时结算）");
            else
                sb.AppendLine("  没有待生效的投资道具");

            var bag = Object.FindAnyObjectByType<BackpackController>();
            if (bag != null)
            {
                if (bag.IsAccuracyBoosted)
                    sb.AppendLine("  谣言鉴别器加成：准确率 " + bag.BoostedAccuracy.ToString("P0"));
                if (bag.MailAdvanceSlots > 0)
                    sb.AppendLine("  邮件加急：等待减少 " + bag.MailAdvanceSlots + " 格");
            }

            statusText.text = sb.ToString();
        }

        private void RefreshList()
        {
            if (content == null) return;

            for (int i = content.childCount - 1; i >= 0; i--) Destroy(content.GetChild(i).gameObject);

            if (ItemUsageLog.Entries.Count == 0)
            {
                var empty = UiKit.Text(content, "空", "还没用过道具", 20f, new Color(0.45f, 0.32f, 0.26f, 1f));
                empty.rectTransform.sizeDelta = new Vector2(380f, 40f);
                if (detailText != null) detailText.text = "点上面的记录看详情";
                return;
            }

            foreach (var entry in ItemUsageLog.Entries)
            {
                var captured = entry;
                string label = (entry.pending ? "⏳ " : "") + entry.summary;
                var btn = UiKit.Plate(content, "记录", label, new Vector2(380f, 44f), new Color(0.30f, 0.17f, 0.12f, 1f), 19f);
                btn.onClick.AddListener(() => ShowDetail(captured));
            }
        }

        private void ShowDetail(ItemLogEntry entry)
        {
            if (detailText == null || entry == null) return;

            var sb = new System.Text.StringBuilder();
            sb.AppendLine("<b>" + entry.itemName + "</b>");
            sb.Append(entry.detail);
            if (entry.money > 0m)
                sb.AppendLine("\n涉及金额：¥" + entry.money.ToString("0.00"));
            detailText.text = sb.ToString();
        }

        private void OnDestroy()
        {
            if (subscribed) ItemUsageLog.Changed -= RefreshList;
        }
    }
}
