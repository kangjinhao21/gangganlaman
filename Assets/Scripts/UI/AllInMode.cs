using Kurumi.Core;
using TMPro;
using UnityEngine;

namespace Kurumi.UI
{
    /// <summary>
    /// ALL IN 模式的玩法层：
    /// 1) 屏幕顶部 5 秒倒计时，归零自动扣 1 格时间；
    /// 2) 每 0.5 秒股票自己随机涨跌 ±5%，另有小概率触发 20%~50% 的大跳动；
    /// 3) 翻牌/打工后倒计时重置，并立刻补（剩余秒数 ×2）跳；
    /// 4) 结算提示 Toast 间隔弹出两句台词。
    /// 只在 GameMode.IsAllIn 时工作，其它模式整个脚本不插手。
    /// </summary>
    public class AllInMode : MonoBehaviour
    {
        [Header("倒计时（秒）")]
        [SerializeField] private float countdownSeconds = 5f;

        [Header("股票自动跳动")]
        [SerializeField] private float tickInterval = 0.5f;
        [SerializeField] private float normalRangePercent = 5f;

        [Tooltip("每次跳动触发大幅波动的概率，可在 Inspector 调整")]
        [Range(0f, 1f)]
        [SerializeField] private float rareChance = 0.005f;

        [SerializeField] private float rareMinPercent = 20f;
        [SerializeField] private float rareMaxPercent = 50f;

        [Header("台词")]
        [SerializeField] private float toastInterval = 12f;
        [SerializeField] private string[] lines =
        {
            "只有抛却理性才是真正的博弈……",
            "所有，或一无所有！",
        };

        [Header("界面")]
        [SerializeField] private TMP_Text countdownLabel;
        [SerializeField] private GameObject countdownRoot;
        [SerializeField] private AInteractionGate interactionGate;
        [SerializeField] private GameObject[] extraPanels;

        private float countdown;
        private float tickTimer;
        private float toastTimer;
        private int lineIndex;
        private int lastWorkCount = -1;
        private CardBoardController board;
        private TimeController clock;
        private WorkController work;
        private bool hooked;

        private bool Active => GameMode.IsAllIn && isActiveAndEnabled;

        private void Awake()
        {
            countdown = Mathf.Max(0.5f, countdownSeconds);
        }

        private void OnEnable()
{
    if (!GameMode.IsAllIn)
    {
        if (countdownRoot != null)
            countdownRoot.SetActive(false);

        enabled = false;
        return;
    }

    if (countdownLabel != null)
        countdownLabel.gameObject.SetActive(true);

    Hook();
    ResetCountdown();
    RefreshCountdownVisibility();
}

        private void OnDisable()
        {
            if (!hooked) return;
            if (board != null)
            {
                board.CardRevealed -= HandleCardRevealed;
                board.DayEndRequested -= HandleDayEnd;
            }
            if (clock != null) clock.DayStarted -= ResetCountdown;
            if (work != null) work.OnWorkCountChanged -= HandleWorkCountChanged;
            hooked = false;
        }

        private void Hook()
        {
            board = FindAnyObjectByType<CardBoardController>();
            clock = FindAnyObjectByType<TimeController>();
            work = FindAnyObjectByType<WorkController>();

            if (board != null)
            {
                board.CardRevealed += HandleCardRevealed;
                board.DayEndRequested += HandleDayEnd;
            }
            if (clock != null) clock.DayStarted += ResetCountdown;
            if (work != null)
            {
                lastWorkCount = work.WorkCount;
                work.OnWorkCountChanged += HandleWorkCountChanged;
            }

            hooked = true;
        }

        private void Update()
        {
            if (!Active) return;

            // 弹窗/暂停时冻结，和游戏时间一致
            if (Time.timeScale <= 0f) return;
            if (board != null && board.IsDayEnded) return;

            float freeze = Kurumi.Core.AllInClock.TakePending();
            if (freeze > 0f) countdown += freeze;

            TickPrice();
            TickCountdown();
            TickToast();
        }

        private void LateUpdate()
        {
            RefreshCountdownVisibility();
        }

private void RefreshCountdownVisibility()
{
    if (countdownRoot == null) return;

    bool visible = Active &&
        interactionGate != null &&
        !interactionGate.AnyWindowOpen &&
        !GameResultPanel.AnyShown;

    if (visible && extraPanels != null)
    {
        foreach (var panel in extraPanels)
        {
            if (panel != null && panel.activeInHierarchy)
            {
                visible = false;
                break;
            }
        }
    }

    if (countdownRoot.activeSelf != visible)
        countdownRoot.SetActive(visible);
}

        // ---------- 价格自动跳动 ----------

        private void TickPrice()
        {
            tickTimer += Time.deltaTime;
            while (tickTimer >= tickInterval)
            {
                tickTimer -= tickInterval;
                ApplyRandomTick();
            }
        }

        private void ApplyRandomTick()
        {
            var economy = StockController.Instance;
            if (economy == null) return;

            float percent;
            if (Random.value < rareChance)
            {
                float magnitude = Random.Range(rareMinPercent, rareMaxPercent);
                percent = Random.value < 0.5f ? -magnitude : magnitude;
            }
            else
            {
                percent = Random.Range(-normalRangePercent, normalRangePercent);
            }

            // 走价格变动接口，投资类道具的修正依旧生效
            economy.ApplyPriceChangePercent(percent);

            // 价格动了之后立刻盯市，跌破平仓线就爆仓
            var margin = Kurumi.Economy.MarginAccount.Instance;
            if (margin != null && margin.LeverOpen && margin.CheckLiquidation())
                ShowBusted(margin);
        }


        private bool bustedShown;

        private void ShowBusted(Kurumi.Economy.MarginAccount margin)
        {
            if (bustedShown) return;
            bustedShown = true;

            var result = Object.FindAnyObjectByType<GameResultPanel>();
            if (result != null)
            {
                result.Show("爆仓了……",
                    "维持担保比例跌破平仓线，" + margin.Multiplier + " 倍杠杆的持仓被强制卖出。\n" +
                    "剩下的钱先还借款，这一轮到此为止。",
                    new Color(0.86f, 0.36f, 0.34f, 1f));
            }
        }

        // ---------- 倒计时 ----------

        private void TickCountdown()
        {
            countdown -= Time.deltaTime;
            if (countdownLabel != null)
                countdownLabel.text = "ALL IN 倒计时 " + Mathf.Max(0f, countdown).ToString("0.0") + "s";

            if (countdown > 0f) return;

            SpendOneTime();
            ResetCountdown();
        }

        private void SpendOneTime()
        {
            if (clock == null) return;

            if (clock.Remaining > 0)
            {
                clock.TrySpend(1);
                if (clock.Remaining == 0 && board != null) board.RequestEndDay();
            }
        }

        private void ResetCountdown()
        {
            countdown = Mathf.Max(0.5f, countdownSeconds);
            tickTimer = 0f;
        }

        // ---------- 翻牌 / 打工：重置并补跳 ----------

        private void HandleCardRevealed(float percent)
        {
            if (!Active) return;
            Burst();
        }

        /// <summary>每日结算时也蹦一句台词（和定时弹出交替推进）。</summary>
        private void HandleDayEnd()
        {
            if (!Active) return;
            ShowNextLine();
        }

        private void HandleWorkCountChanged()
        {
            if (!Active || work == null) return;

            if (work.WorkCount < lastWorkCount) Burst();
            lastWorkCount = work.WorkCount;
        }

        /// <summary>按当前剩余倒计时放大：剩 3.2 秒就补 6 跳。</summary>
        private void Burst()
        {
            int steps = Mathf.Max(0, Mathf.RoundToInt(countdown * 2f));
            for (int i = 0; i < steps; i++) ApplyRandomTick();
            ResetCountdown();
        }

        // ---------- 台词 ----------

        private void ShowNextLine()
        {
            if (lines == null || lines.Length == 0) return;
            SettlementToast.Notify(lines[lineIndex % lines.Length], false);
            lineIndex++;
        }

        private void TickToast()
        {
            if (lines == null || lines.Length == 0) return;

            toastTimer += Time.deltaTime;
            if (toastTimer < toastInterval) return;

            toastTimer = 0f;
            ShowNextLine();
        }
    }
}
