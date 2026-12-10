using Kurumi.Core;
using TMPro;
using UnityEngine;

namespace Kurumi.UI
{
    /// <summary>
    /// ALL IN 模式模式芥法模式姐：
    /// 1) 模式幕模式 5 模式诫倒模式时模式皆讹模式 1 模式时模式戒；
    /// 2) 每 0.5 模式狡憋模式约模式角碉模式 模式5%模式小模式绞达模式 20%~50% 模式侥达模式
    /// 3) 模式/模式津工后倒硷模式时模式矫ｏ模式教诧模式剩模式 模式2模式
    /// 4) ??????? Toast ???????????????
    /// 只模式 GameMode.IsAllIn 时模式模式模式脚憋模式街★模式
    /// </summary>
    public class AllInMode : MonoBehaviour
    {
        [Header("模式时模式诫）")]
        [SerializeField] private float countdownSeconds = 5f;

        [Header("模式票模式皆讹模式")]
        [SerializeField] private float tickInterval = 0.5f;
        [SerializeField] private float normalRangePercent = 5f;

        /// <summary>模式态模式角碉模式饺ｏ模式较碉模式效模式要模式</summary>
        public static float NormalRangePercent
        {
            get
            {
                var inst = FindAnyObjectByType<AllInMode>(FindObjectsInactive.Include);
                return inst != null ? inst.normalRangePercent : 5f;
            }
        }

        [Tooltip("???????????????????????????? Inspector ????")]
        [Range(0f, 1f)]
        [SerializeField] private float rareChance = 0.005f;

        [SerializeField] private float rareMinPercent = 20f;
        [SerializeField] private float rareMaxPercent = 50f;

        [Header("台模式")]
        [SerializeField] private float toastInterval = 12f;
        [SerializeField] private string[] lines =
        {
            "只模式却模式皆诧模式侥诧模式侥★模式",
            "模式叫ｏ模式一模式叫ｏ模式",
        };

        [Header("模式")]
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
        // ALL IN ??????????????????
        [System.Serializable]
        public class State
        {
            public float countdown;
            public float freezeLeft;
            public float tickTimer;
            public float toastTimer;
            public int lineIndex;

            // 砸瓦鲁多暂停状态。
            public bool pausedUntilAction;

            // 保存嘉豪效果期间冻结的倒计时文字。
            public string countdownLabelText;
        }

        // 模式取模式前 ALL IN 模式模式状态模式
        public State CaptureState()
        {
            return new State
            {
                countdown = Mathf.Max(0f, countdown),
                freezeLeft = Mathf.Max(0f, freezeLeft),
                tickTimer = tickTimer,
                toastTimer = toastTimer,
                lineIndex = lineIndex,

                pausedUntilAction = PausedUntilAction,

                countdownLabelText = countdownLabel != null
                    ? countdownLabel.text
                    : ""
            };
        }

        // 模式时模式角凤模式为模式效模式侥非革模式
        private static bool ValidTimer(float value)
        {
            return !float.IsNaN(value) &&
                !float.IsInfinity(value) &&
                value >= 0f;
        }

        // ??? ALL IN ?浵???????????
        public bool ValidateState(State state)
        {
            return state != null &&
                ValidTimer(state.countdown) &&
                ValidTimer(state.freezeLeft) &&
                ValidTimer(state.tickTimer) &&
                ValidTimer(state.toastTimer) &&
                state.lineIndex >= 0;
        }


        // 直模式接恢革模式 ALL IN 模式状态模式执模式戏模式为模式
        public void RestoreState(State state)
        {
            if (!ValidateState(state))
            {
                throw new System.ArgumentException(
                    "ALL IN 快照无效。");
            }

            countdown = state.countdown;
            freezeLeft = state.freezeLeft;
            tickTimer = state.tickTimer;
            toastTimer = state.toastTimer;
            lineIndex = state.lineIndex;

            // 恢复砸瓦鲁多暂停状态。
            PausedUntilAction = state.pausedUntilAction;

            bustedShown = false;

            // 同步当前打工次数。
            lastWorkCount = work != null
                ? work.WorkCount
                : -1;

            // 恢复倒计时显示。
            if (countdownLabel != null)
            {
                if (PausedUntilAction)
                {
                    countdownLabel.text = "ALL IN 已暂停";
                }
                else if (!string.IsNullOrEmpty(
                    state.countdownLabelText))
                {
                    countdownLabel.text =
                        state.countdownLabelText;
                }
                else
                {
                    countdownLabel.text =
                        "ALL IN 倒计时 " +
                        countdown.ToString("0.0") +
                        "s";
                }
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
            if (countdownLabel != null)
            {
                var f = countdownLabel.font;
                if (f == null || f.name.StartsWith("LiberationSans"))
                    countdownLabel.font = Kurumi.UI.UiKit.Font;
            }

            countdown = Mathf.Max(0.5f, countdownSeconds) + Kurumi.Core.AllModeEffects.CountdownBonus;
        }

        private void OnEnable()
{
    // ????????????????????????????????????????????л???
    // 只模式时状态 Hook 模式 interactionGate 一直模式 null模式CanRunGameplay 模式为 false模式
    Hook();

    if (!GameMode.IsAllIn)
    {
        // 模式要模式 enabled = false模式一模式皆关碉模式揭裁伙模式津开★模式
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
            if (clock != null) clock.DayStarted -= HandleDayStarted;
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
            if (clock != null) clock.DayStarted += HandleDayStarted;
            if (work != null)
            {
                lastWorkCount = work.WorkCount;
                work.OnWorkCountChanged += HandleWorkCountChanged;
            }

            hooked = true;
        }

        // 砸瓦鲁多：剩余暂停秒数
        [System.NonSerialized] public float freezeLeft;

        private void Update()
        {
            if (GameMode.IsAllIn && !hooked)
                Hook();

            if (!CanRunGameplay ||
                Kurumi.Save.SaveSystem.PendingRestore ||
                (board != null && board.IsDayEnded))
                return;

            // 接收道具提供的冻结时间。
            float freeze = Kurumi.Core.AllInClock.TakePending();

            if (freeze > 0f)
                freezeLeft += freeze;

            // 打开其他窗口时暂停运行。
            if (HasOpenWindow())
            {
                TickToast();
                return;
            }

            // 冻结期间停止行情和倒计时，
            // 但冻结时间本身必须正常减少。
            if (freezeLeft > 0f)
            {
                freezeLeft = Mathf.Max(
                    0f,
                    freezeLeft - Time.unscaledDeltaTime);

                if (countdownLabel != null)
                {
                    countdownLabel.text =
                        "ALL IN 暂停 " +
                        freezeLeft.ToString("0.0") + "s";
                }

                TickToast();
                return;
            }

            TickPrice();

            if (!CanRunGameplay)
                return;

            TickCountdown();

            if (!CanRunGameplay)
                return;

            TickToast();
        }

        // 模式榈鼻帮模式欠模式节打开的达模式节★模式
        private bool HasOpenWindow()
        {
            if (interactionGate == null) return true;

            // ??鴰????????????????
            if (interactionGate.AnyWindowOpen) return true;

            // ?????????????
            // 常见面板兜底：只要显示层处于激活状态就算打开
            if (AnyRootOpen("ShopPanel") || AnyRootOpen("BackpackPanel(鑳屽寘鐣岄潰)") ||
                AnyRootOpen("LoanPanelRoot") || AnyRootOpen("LeveragePanelRoot") ||
                AnyRootOpen("StatusPanelRoot") || AnyRootOpen("LeverageHelpRoot") ||
                AnyRootOpen("TutorialPanelRoot"))
                return true;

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


        private bool AnyRootOpen(string rootName)
        {
            var go = GameObject.Find(rootName);
            if (go == null) return false;
            var vis = go.transform.Find("显示层");
            if (vis != null) return vis.gameObject.activeInHierarchy;

            var content = go.transform.Find("Content");
            if (content != null) return content.gameObject.activeInHierarchy;

            return false;
        }

        private void LateUpdate()
        {
            RefreshCountdownVisibility();
        }

        private void RefreshCountdownVisibility()
        {
            if (countdownRoot == null) return;

            // 只模式戏模式没模式叫打开达模式时模式
            // 模式示模式时模式
            bool visible = CanRunGameplay && !HasOpenWindow();

            if (countdownRoot.activeSelf != visible)
                countdownRoot.SetActive(visible);
        }

        // ---------- 模式桔革模式皆讹模式 ----------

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

            // 小概率出现大幅波动。
            if (Random.value < rareChance)
            {
                float magnitude = Random.Range(
                    rareMinPercent,
                    rareMaxPercent);

                percent = Random.value < 0.5f
                    ? -magnitude
                    : magnitude;
            }
            else
            {
                // 普通自动行情。
                percent = Random.Range(
                    -normalRangePercent,
                    normalRangePercent);
            }

            // 计算自动行情的特殊效果。
            percent = AllModeEffects.AdjustAutomaticPercent(
                percent);

            // 应用行情变化。
            economy.ApplyPriceChangePercent(percent);

            if (!CanRunGameplay) return;

            // 保留杠杆爆仓检查。
            var margin = Kurumi.Economy.MarginAccount.Instance;

            if (margin != null &&
                margin.LeverOpen &&
                margin.CheckLiquidation())
            {
                ShowBusted(margin);
            }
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
                    "模式剿★模式",
                    "维模式街碉模式平模式竭ｏ模式" + margin.Multiplier +
                    " 模式杰杆的持仓憋模式强模式\n" +
                    "???????????????????????",
                    new Color(0.86f, 0.36f, 0.34f, 1f));
            }
            else
            {
                GameSession.SetOver("Bankruptcy");
                interactionGate?.SetGameOver(true);
                Debug.LogError("[A] 缺模式劫模式");
            }
        }

        // ---------- 模式时 ----------

        /// <summary>模式鲁模式洁：模式时模式停模式直模式揭伙模式蔚模式</summary>
        public static bool PausedUntilAction { get; private set; }

        public static void PauseUntilAction()
        {
            PausedUntilAction = true;
        }

        public static void ResumeAfterAction()
        {
            PausedUntilAction = false;
        }

        private void TickCountdown()
        {
            if (PausedUntilAction)
            {
                if (countdownLabel != null)
                    countdownLabel.text = "ALL IN 暂停";

                return;
            }

            countdown -= Time.deltaTime *
                AllModeEffects.CountdownSpeed;

            if (countdownLabel != null &&
                !AllModeEffects.JiaHaoActive)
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

        private void HandleDayStarted()
        {
            freezeLeft = 0f;

            ResetCountdown();
        }
        private void ResetCountdown()
        {
            countdown = Mathf.Max(0.5f, countdownSeconds) + Kurumi.Core.AllModeEffects.CountdownBonus;
            tickTimer = 0f;
        }

        // ---------- 模式 / 模式津工ｏ模式矫诧模式 ----------

        private void HandleCardRevealed(float percent)
        {
            if (!CanRunGameplay) return;

            Burst();
        }

        /// <summary>每模式秸模式时也模式一模式台模式绞ｏ模式酵讹模式时模式狡模式</summary>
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

        /// <summary>??????????????? 3.2 ???? 6 ????</summary>
        private void Burst()
        {
            if (!CanRunGameplay ||
    freezeLeft > 0f ||
    Kurumi.Core.AllInClock.CapturePending() > 0f)
                return;

            int steps = Mathf.Max(
                0, Mathf.RoundToInt(countdown * 2f));

            for (int i = 0; i < steps; i++)
            {
                ApplyRandomTick();

                if (!CanRunGameplay) return;
            }

            ResetCountdown();
        }

        // ---------- 台模式 ----------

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
