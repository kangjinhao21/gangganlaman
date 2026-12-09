using Kurumi.Core;
using TMPro;
using UnityEngine;

namespace Kurumi.UI
{
    /// <summary>
    /// ALL IN ģʽ���淨�㣺
    /// 1) ��Ļ���� 5 �뵹��ʱ�������Զ��� 1 ��ʱ�䣻
    /// 2) ÿ 0.5 ���Ʊ�Լ�����ǵ� ��5%������С���ʴ��� 20%~50% �Ĵ�������
    /// 3) ����/�򹤺󵹼�ʱ���ã������̲���ʣ������ ��2������
    /// 4) ������ʾ Toast �����������̨�ʡ�
    /// ֻ�� GameMode.IsAllIn ʱ����������ģʽ�����ű������֡�
    /// </summary>
    public class AllInMode : MonoBehaviour
    {
        [Header("����ʱ���룩")]
        [SerializeField] private float countdownSeconds = 5f;

        [Header("��Ʊ�Զ�����")]
        [SerializeField] private float tickInterval = 0.5f;
        [SerializeField] private float normalRangePercent = 5f;

        /// <summary>��̬�ǵ����ȣ��������ϵ�Ч��Ҫ��������</summary>
        public static float NormalRangePercent
        {
            get
            {
                var inst = FindAnyObjectByType<AllInMode>(FindObjectsInactive.Include);
                return inst != null ? inst.normalRangePercent : 5f;
            }
        }

        [Tooltip("ÿ������������������ĸ��ʣ����� Inspector ����")]
        [Range(0f, 1f)]
        [SerializeField] private float rareChance = 0.005f;

        [SerializeField] private float rareMinPercent = 20f;
        [SerializeField] private float rareMaxPercent = 50f;

        [Header("̨��")]
        [SerializeField] private float toastInterval = 12f;
        [SerializeField] private string[] lines =
        {
            "ֻ����ȴ���Բ��������Ĳ��ġ���",
            "���У���һ�����У�",
        };

        [Header("����")]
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
        // ALL IN ģʽ��Ҫ���������״̬��
        [System.Serializable]
        public class State
        {
            public float countdown;
            public float tickTimer;
            public float toastTimer;
            public int lineIndex;
        }

        // ��ȡ��ǰ ALL IN ģʽ������״̬��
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

        // ����ʱ�����Ƿ�Ϊ��Ч�ķǸ�����
        private static bool ValidTimer(float value)
        {
            return !float.IsNaN(value) &&
                !float.IsInfinity(value) &&
                value >= 0f;
        }

        // ��� ALL IN �浵�����Ƿ�Ϸ���
        public bool ValidateState(State state)
        {
            return state != null &&
                ValidTimer(state.countdown) &&
                ValidTimer(state.tickTimer) &&
                ValidTimer(state.toastTimer) &&
                state.lineIndex >= 0;
        }


        // ֱ�ӻָ� ALL IN ����״̬��������ִ����Ϸ��Ϊ��
        public void RestoreState(State state)
        {
            if (!ValidateState(state))
                throw new System.ArgumentException(
                    "ALL IN ������Ч��");

            countdown = state.countdown;
            tickTimer = state.tickTimer;
            toastTimer = state.toastTimer;
            lineIndex = state.lineIndex;

            // �����浵�������Ѿ����ֵ���Ϸ��
            bustedShown = false;

            // ͬ����ǰ�򹤴����������������󴥷����鲹����
            lastWorkCount = work != null
                ? work.WorkCount
                : -1;

            // ˢ�µ���ʱ���֡�
            if (countdownLabel != null)
            {
                countdownLabel.text =
                    "ALL IN ����ʱ " +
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
    // ���۵�ǰ��ʲôģʽ�����Ȱ����ýӺã�ģʽ�����ڳ������غ���л���
    // ֻ����ʱ״̬ Hook ���� interactionGate һֱ�� null��CanRunGameplay ��Ϊ false��
    Hook();

    if (!GameMode.IsAllIn)
    {
        // ��Ҫ������ enabled = false��һ���Թص������Ҳû����򿪡�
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

        // 砸瓦鲁多：剩余暂停秒数
        [System.NonSerialized] public float freezeLeft;

        private void Update()
        {
            if (GameMode.IsAllIn && !hooked)
                Hook();

            if (!CanRunGameplay ||
                (board != null && board.IsDayEnded))
                return;

            float freeze = Kurumi.Core.AllInClock.TakePending();

            if (freeze > 0f)
                freezeLeft += freeze;

            // 暂停期间价格与倒计时一起停
            if (HasOpenWindow() || freezeLeft > 0f)
            {
                TickToast();
                return;
            }

            TickPrice();

            if (!CanRunGameplay) return;

            if (freezeLeft > 0f)
            {
                freezeLeft -= Time.unscaledDeltaTime;
                if (countdownLabel != null) countdownLabel.text = "ALL IN ��ͣ " + Mathf.Max(0f, freezeLeft).ToString("0.0") + "s";
                return;
            }

            // 任何面板打开时倒计时暂停
            if (!HasOpenWindow())
                TickCountdown();

            if (!CanRunGameplay) return;

            TickToast();
        }

        // ��鵱ǰ�Ƿ���ڴ򿪵Ĵ��ڡ�
        private bool HasOpenWindow()
        {
            if (interactionGate == null) return true;

            // ��鴰�ڹ������ѵǼǵĴ��ڡ�
            if (interactionGate.AnyWindowOpen) return true;

            // ������ǼǵĴ��ڡ�
            // 常见面板兜底：只要显示层处于激活状态就算打开
            if (AnyRootOpen("ShopPanel") || AnyRootOpen("BackpackPanel(背包界面)") ||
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

            // ֻ����Ϸ����������û�д򿪴���ʱ��
            // ����ʾ��������ʱ����
            bool visible = CanRunGameplay && !HasOpenWindow();

            if (countdownRoot.activeSelf != visible)
                countdownRoot.SetActive(visible);
        }

        // ---------- �۸��Զ����� ----------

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

            // �߼۸�䶯�ӿڣ�Ͷ������ߵ�����������Ч
            economy.ApplyPriceChangePercent(percent);
            if (!CanRunGameplay) return;

            // �۸���֮�����̶��У�����ƽ���߾ͱ���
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
                    "�����ˡ���",
                    "ά�ֵ�����������ƽ���ߣ�" + margin.Multiplier +
                    " ���ܸ˵ĳֱֲ�ǿ��������\n" +
                    "ʣ�µ�Ǯ�Ȼ�����һ�ֵ���Ϊֹ��",
                    new Color(0.86f, 0.36f, 0.34f, 1f));
            }
            else
            {
                GameSession.SetOver("Bankruptcy");
                interactionGate?.SetGameOver(true);
                Debug.LogError("[A] ȱ�ٽ�����");
            }
        }

        // ---------- ����ʱ ----------

        /// <summary>����³�ࣺ����ʱ��ͣ��ֱ�������һ�ε����</summary>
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
                    countdownLabel.text = "ALL IN ����ͣ";

                if (PausedUntilAction) return;
            }

            countdown -= Time.deltaTime * Kurumi.Core.AllModeEffects.CountdownSpeed;

            if (countdownLabel != null && !Kurumi.Core.AllModeEffects.JiaHaoActive)
            {
                countdownLabel.text = "ALL IN ����ʱ " +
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

        // ---------- ���� / �򹤣����ò����� ----------

        private void HandleCardRevealed(float percent)
        {
            if (!CanRunGameplay) return;

            Burst();
        }

        /// <summary>ÿ�ս���ʱҲ��һ��̨�ʣ��Ͷ�ʱ���������ƽ�����</summary>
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

        /// <summary>����ǰʣ�൹��ʱ�Ŵ�ʣ 3.2 ��Ͳ� 6 ����</summary>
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

        // ---------- ̨�� ----------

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
