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

        /// <summary>常态涨跌幅度（蒸蒸日上等效果要读它）。</summary>
        public static float NormalRangePercent
        {
            get
            {
                var inst = FindAnyObjectByType<AllInMode>(FindObjectsInactive.Include);
                return inst != null ? inst.normalRangePercent : 5f;
            }
        }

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
        // ALL IN 模式需要保存的运行状态。
        [System.Serializable]
        public class State
        {
            public float countdown;
            public float tickTimer;
            public float toastTimer;
            public int lineIndex;
        }

        // 获取当前 ALL IN 模式的运行状态。
        public State CaptureState()
        {
            return new State
            {
                countdown = this.countdown,
                tickTimer = this.tickTimer,
                toastTimer = this.toastTimer,
                lineIndex = this.lineIndex
            };
        }

        // 检查计时数据是否为有效的非负数。
        private static bool ValidTimer(float value)
        {
            return !float.IsNaN(value) &&
                !float.IsInfinity(value) &&
                value >= 0f;
        }

        // 检查 ALL IN 存档数据是否合法。
        public bool ValidateState(State state)
        {
            return state != null &&
                ValidTimer(state.countdown) &&
                ValidTimer(state.tickTimer) &&
                ValidTimer(state.toastTimer) &&
                state.lineIndex >= 0;
        }


        // 直接恢复 ALL IN 运行状态，不重新执行游戏行为。
        public void RestoreState(State state)
        {
            if (!ValidateState(state))
                throw new System.ArgumentException(
                    "ALL IN 快照无效。");

            countdown = state.countdown;
            tickTimer = state.tickTimer;
            toastTimer = state.toastTimer;
            lineIndex = state.lineIndex;

            // 正常存档不包含已经爆仓的游戏。
            bustedShown = false;

            // 同步当前打工次数，避免读档后错误触发行情补跳。
            lastWorkCount = work != null
                ? work.WorkCount
                : -1;

            // 刷新倒计时文字。
            if (countdownLabel != null)
            {
                countdownLabel.text =
                    "ALL IN 倒计时 " +
                    countdown.ToString("0.0") + "s";
            }

            RefreshCountdownVisibility();
        }

        private bool Active => GameMode.IsAllIn && isActiveAndEnabled;
        private bool CanRunGameplay => Active &&
    !bustedShown &&
    !GameSession.IsOver &&
    !GameResultPanel.AnyShown &&
    interactionGate != null &&
    !interactionGate.IsRestoring &&
    !interactionGate.IsGameOver &&
    Time.timeScale > 0f;

        private void Awake()
        {
            countdown = Mathf.Max(0.5f, countdownSeconds) + Kurumi.Core.AllModeEffects.CountdownBonus;
        }

        private void OnEnable()
{
    // 无论当前是什么模式，都先把引用接好：模式可能在场景加载后才切换，
    // 只按当时状态 Hook 会让 interactionGate 一直是 null，CanRunGameplay 恒为 false。
    Hook();

    if (!GameMode.IsAllIn)
    {
        // 不要在这里 enabled = false：一次性关掉后就再也没机会打开。
        if (countdownRoot != null)
            countdownRoot.SetActive(false);

        if (countdownLabel != null)
            countdownLabel.gameObject.SetActive(false);

        return;
    }

    if (countdownLabel != null)
        countdownLabel.gameObject.SetActive(true);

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
            if (hooked) return;

            interactionGate = FindAnyObjectByType<AInteractionGate>(FindObjectsInactive.Include);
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
            if (GameMode.IsAllIn && !hooked)
                Hook();

            if (!CanRunGameplay ||
                (board != null && board.IsDayEnded))
                return;

            float freeze = Kurumi.Core.AllInClock.TakePending();

            if (freeze > 0f)
                countdown += freeze;

            TickPrice();

            if (!CanRunGameplay) return;

            TickCountdown();

            if (!CanRunGameplay) return;

            TickToast();
        }

        // 检查当前是否存在打开的窗口。
        private bool HasOpenWindow()
        {
            if (interactionGate == null) return true;

            // 检查窗口管理器已登记的窗口。
            if (interactionGate.AnyWindowOpen) return true;

            // 检查额外登记的窗口。
            if (extraPanels != null)
            {
                foreach (var panel in extraPanels)
                {
                    if (panel != null && panel.activeInHierarchy)
                        return true;
                }
            }

            return false;
        }

        private void LateUpdate()
        {
            RefreshCountdownVisibility();
        }

        private void RefreshCountdownVisibility()
        {
            if (countdownRoot == null) return;

            // 只有游戏正常运行且没有打开窗口时，
            // 才显示完整倒计时条。
            bool visible = CanRunGameplay && !HasOpenWindow();

            if (countdownRoot.activeSelf != visible)
                countdownRoot.SetActive(visible);
        }

        // ---------- 价格自动跳动 ----------

        private void TickPrice()
        {
            tickTimer += Time.deltaTime;

            float effectiveInterval = tickInterval / Mathf.Max(0.01f, Kurumi.Core.AllModeEffects.TickSpeed);

            while (tickTimer >= effectiveInterval)
            {
                tickTimer -= effectiveInterval;

                ApplyRandomTick();

                if (!CanRunGameplay) return;
            }
        }

        private void ApplyRandomTick()
        {
            if (!CanRunGameplay) return;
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
            if (!CanRunGameplay) return;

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
                result.ShowEnding(
                    GameResultPanel.EndingKind.Bankruptcy,
                    "爆仓了……",
                    "维持担保比例跌破平仓线，" + margin.Multiplier +
                    " 倍杠杆的持仓被强制卖出。\n" +
                    "剩下的钱先还借款，这一轮到此为止。",
                    new Color(0.86f, 0.36f, 0.34f, 1f));
            }
            else
            {
                GameSession.SetOver("Bankruptcy");
                interactionGate?.SetGameOver(true);
                Debug.LogError("[A] 缺少结局面板");
            }
        }

        // ---------- 倒计时 ----------

        /// <summary>砸瓦鲁多：倒计时暂停，直到玩家下一次点击。</summary>
        public static bool PausedUntilAction { get; private set; }
        private static float pausedAt;

        public static void PauseUntilAction()
        {
            PausedUntilAction = true;
            pausedAt = Time.unscaledTime;
        }

        private void TickCountdown()
        {
            if (PausedUntilAction)
            {
                if (Time.unscaledTime - pausedAt > 0.25f &&
                    UnityEngine.InputSystem.Mouse.current != null &&
                    UnityEngine.InputSystem.Mouse.current.leftButton.wasPressedThisFrame)
                {
                    PausedUntilAction = false;
                }

                if (countdownLabel != null)
                    countdownLabel.text = "ALL IN 已暂停";

                if (PausedUntilAction) return;
            }

            countdown -= Time.deltaTime * Kurumi.Core.AllModeEffects.CountdownSpeed;

            if (countdownLabel != null && !Kurumi.Core.AllModeEffects.JiaHaoActive)
            {
                countdownLabel.text = "ALL IN 倒计时 " +
                    Mathf.Max(0f, countdown).ToString("0.0") +
                    "s";
            }

            if (countdown > 0f) return;

            SpendOneTime();

            if (!CanRunGameplay) return;

            ResetCountdown();
        }

        private void SpendOneTime()
        {
            if (!CanRunGameplay) return;

            if (clock == null) return;

            if (clock.Remaining > 0)
            {
                clock.TrySpend(1);

                if (clock.Remaining == 0 && board != null)
                    board.RequestEndDay();
            }
        }

        private void ResetCountdown()
        {
            countdown = Mathf.Max(0.5f, countdownSeconds) + Kurumi.Core.AllModeEffects.CountdownBonus;
            tickTimer = 0f;
        }

        // ---------- 翻牌 / 打工：重置并补跳 ----------

        private void HandleCardRevealed(float percent)
        {
            if (!CanRunGameplay) return;

            Burst();
        }

        /// <summary>每日结算时也蹦一句台词（和定时弹出交替推进）。</summary>
        private void HandleDayEnd()
        {
            if (!CanRunGameplay) return;

            ShowNextLine();
        }

        private void HandleWorkCountChanged()
        {
            if (work == null) return;

            int current = work.WorkCount;

            bool decreased =
                lastWorkCount >= 0 &&
                current < lastWorkCount;

            lastWorkCount = current;

            if (!CanRunGameplay || !decreased) return;

            Burst();
        }

        /// <summary>按当前剩余倒计时放大：剩 3.2 秒就补 6 跳。</summary>
        private void Burst()
        {
            if (!CanRunGameplay) return;

            int steps = Mathf.Max(
                0, Mathf.RoundToInt(countdown * 2f));

            for (int i = 0; i < steps; i++)
            {
                ApplyRandomTick();

                if (!CanRunGameplay) return;
            }

            ResetCountdown();
        }

        // ---------- 台词 ----------

        private void ShowNextLine()
        {
            if (!CanRunGameplay) return;

            if (lines == null || lines.Length == 0)
                return;

            SettlementToast.Notify(
                lines[lineIndex % lines.Length], false);

            lineIndex++;
        }

        private void TickToast()
        {
            if (!CanRunGameplay) return;

            if (lines == null || lines.Length == 0)
                return;

            toastTimer += Time.deltaTime;

            if (toastTimer < toastInterval) return;

            toastTimer = 0f;

            ShowNextLine();
        }
    }
}
