using Kurumi.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Kurumi.UI
{
    /// <summary>
    /// 「小久的状态」面板。常驻在游戏场景里（不程序化生成），这里只负责填数据：
    /// 左半边写当前生效中的东西，右半边用 rowTemplate 复制出道具使用历史。
    /// </summary>
    public class CharacterStatsPanel : MonoBehaviour
    {
        [Header("面板")]
        [SerializeField] private GameObject visibleRoot;
        [SerializeField] private Button closeButton;

        [Header("数据区")]
        [SerializeField] private TextMeshProUGUI statusText;
        [SerializeField] private TextMeshProUGUI detailText;

        [Header("历史列表")]
        [Tooltip("滚动内容节点，需要 VerticalLayoutGroup + ContentSizeFitter")]
        [SerializeField] private RectTransform content;
        [Tooltip("列表行的模板：一个带 Button 的预制行，默认隐藏，刷新时复制")]
        [SerializeField] private RectTransform rowTemplate;

        private bool subscribed;
        private bool initialized;

        public static CharacterStatsPanel Instance { get; private set; }

        private void Awake()
        {
            if (initialized) return;
            initialized = true;

            Instance = this;
            if (visibleRoot == null) visibleRoot = gameObject;
            visibleRoot.SetActive(false);

            if (closeButton != null) closeButton.onClick.AddListener(Close);

            if (!subscribed)
            {
                ItemUsageLog.Changed += RefreshList;
                subscribed = true;
            }
        }

        public static void Show()
        {
            if (Instance == null)
            {
                Instance = Object.FindAnyObjectByType<CharacterStatsPanel>(FindObjectsInactive.Include);
                if (Instance != null) Instance.Awake();
            }

            if (Instance == null)
            {
                Debug.LogError("[CharacterStats] 场景里没有 CharacterStatsPanel，请先用 Tools/GH2026/生成角色状态面板 建一次");
                return;
            }

            Instance.Open();
        }

        public void Open()
        {
            if (visibleRoot == null) visibleRoot = gameObject;
            visibleRoot.SetActive(true);
            RefreshStatus();
            RefreshList();
            Debug.Log("[CharacterStats] 打开状态面板，历史记录 " + ItemUsageLog.Entries.Count + " 条");
        }

        // 面板开着的时候持续刷新，让概率跟着事件和剩余时间变化。
        private float nextRefreshAt;

        private void Update()
        {
            if (visibleRoot == null || !visibleRoot.activeInHierarchy) return;
            if (Time.unscaledTime < nextRefreshAt) return;

            nextRefreshAt = Time.unscaledTime + 0.5f;
            RefreshStatus();
        }

        public void Close()
        {
            if (visibleRoot == null) visibleRoot = gameObject;
            visibleRoot.SetActive(false);
        }

        private void RefreshStatus()
        {
            if (statusText == null) return;
            try { RefreshStatusCore(); }
            catch (System.Exception e)
            {
                if (warnedOnce) return;
                warnedOnce = true;
                Debug.LogWarning("[CharacterStats] 状态面板读取数据失败：" + e.Message);
            }
        }

        private bool warnedOnce;

        private void RefreshStatusCore()
        {
            var sb = new System.Text.StringBuilder();

            var market = Object.FindAnyObjectByType<MarketEventController>();
            if (market != null)
            {
                float upChance = market.EffectiveUpChance;
                float delta = market.UpChanceDelta;
                float upLow = market.upRange.x + market.UpMagnitudeShift;
                float upHigh = market.upRange.y + market.UpMagnitudeShift;
                float downLow = market.downRange.x + market.DownMagnitudeShift;
                float downHigh = market.downRange.y + market.DownMagnitudeShift;

                bool baby = GameMode.ShowsTrueOdds;

                sb.AppendLine("<b>股票翻牌</b>");

                if (baby)
                {
                    sb.AppendLine("  上涨概率 " + upChance.ToString("0") + "%"
                                  + (Mathf.Abs(delta) >= 0.01f
                                      ? "（基础 " + market.baseUpChance.ToString("0") + "%，事件 "
                                        + (delta > 0 ? "+" : "") + delta.ToString("0") + " 点）"
                                      : "（当前没有事件加成）"));
                    sb.AppendLine("  涨幅 " + upLow.ToString("0") + "–" + upHigh.ToString("0") + "%"
                                  + "，跌幅 " + downLow.ToString("0") + "–" + downHigh.ToString("0") + "%");
                    sb.AppendLine("  下跌概率 " + (100f - upChance).ToString("0") + "%");
                }
                else if (market.ActiveEventCount > 0)
                {
                    sb.AppendLine("  当前有 " + market.ActiveEventCount + " 个事件在影响涨跌，");
                    sb.AppendLine("  具体方向和幅度请自行判断。");
                }
                else
                {
                    sb.AppendLine("  当前没有事件影响，涨跌各半。");
                }

                sb.AppendLine("  翻牌时插入事件 " + market.insertChance.ToString("0") + "%");
                sb.AppendLine();

                sb.AppendLine("<b>进行中的事件</b>");
                if (market.ActiveEventCount > 0)
                    sb.Append(market.DescribeActiveEvents(baby));
                else
                    sb.AppendLine("  没有进行中的事件");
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

            sb.AppendLine("<b>已使用、等待生效</b>");
            var resolver = Object.FindAnyObjectByType<InvestmentItemResolver>();
            if (resolver != null && resolver.HasPending)
                sb.AppendLine("  " + resolver.PendingName + "（下一次翻牌结算）");
            else
                sb.AppendLine("  没有待生效的投资道具");

            var bag = Object.FindAnyObjectByType<BackpackController>();
            if (bag != null)
            {
                if (bag.IsAccuracyBoosted)
                    sb.AppendLine("  谣言鉴别器：准确率 " + bag.BoostedAccuracy.ToString("P0"));
                if (bag.MailAdvanceSlots > 0)
                    sb.AppendLine("  邮件加急：等待减少 " + bag.MailAdvanceSlots + " 格");
            }

            statusText.text = sb.ToString();
        }

        private void RefreshList()
        {
            if (content == null || rowTemplate == null) return;

            for (int i = content.childCount - 1; i >= 0; i--)
            {
                var child = content.GetChild(i);
                if (child == rowTemplate) continue;
                Destroy(child.gameObject);
            }

            rowTemplate.gameObject.SetActive(false);
            int rows = 0;

            // 先列「进行中的事件」：事件给的是正面还是负面效果，玩家要能直接看到
            var market = FindAnyObjectByType<MarketEventController>();
            if (market != null)
            {
                string desc = market.DescribeActiveEvents(true);
                if (!string.IsNullOrEmpty(desc))
                {
                    foreach (var raw in desc.Split('\n'))
                    {
                        string line = raw.Trim();
                        if (line.Length == 0) continue;
                        AddRow("事件  " + line,
                            "<b>进行中的事件</b>\n" + line +
                            "\n（这条事件的涨跌影响已经算进「股票翻牌」的概率里了）");
                        rows++;
                    }
                }
            }

            foreach (var entry in ItemUsageLog.Entries)
            {
                string label = (entry.pending ? "⏳ " : "") + entry.summary;
                string detail = "<b>" + entry.itemName + "</b>\n" +
                                (string.IsNullOrEmpty(entry.detail) ? entry.summary : entry.detail);
                if (entry.money > 0m) detail += "\n涉及金额：¥" + entry.money.ToString("0.00");
                AddRow(label, detail);
                rows++;
            }

            if (rows == 0 && detailText != null)
                detailText.text = "还没有道具或事件记录";
        }

        private void AddRow(string label, string detail)
        {
            var row = Instantiate(rowTemplate, content);
            row.gameObject.SetActive(true);
            row.name = "记录_" + label;

            var text = row.GetComponentInChildren<TMP_Text>(true);
            if (text != null) text.text = label;

            var button = row.GetComponent<Button>();
            if (button == null) button = row.gameObject.AddComponent<Button>();
            string capturedDetail = detail;
            button.onClick.AddListener(() => { if (detailText != null) detailText.text = capturedDetail; });
        }

        private void ShowDetail(ItemLogEntry entry)
        {
            if (detailText == null || entry == null) return;

            var sb = new System.Text.StringBuilder();
            sb.AppendLine("<b>" + entry.itemName + "</b>");
            sb.Append(entry.detail);
            if (entry.money > 0m) sb.AppendLine("\n涉及金额：¥" + entry.money.ToString("0.00"));
            detailText.text = sb.ToString();
        }
    }
}
