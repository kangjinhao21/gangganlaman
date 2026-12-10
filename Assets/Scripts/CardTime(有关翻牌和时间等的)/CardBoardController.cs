using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 确保挂载该脚本的对象同时具有时间控制器
[RequireComponent(typeof(TimeController))]
public partial class CardBoardController : MonoBehaviour
{
    // 牌阵大小，4 表示生成 4×4 的牌阵
    [Header("Board Settings")]
    [SerializeField] private int boardSize = 4;

    // Integration scene uses its authored cell size; legacy scenes retain auto sizing.
    [SerializeField] private bool useConfiguredCellSize;

    // 放置所有卡牌的 UI 容器
    [SerializeField] private RectTransform gridParent;

    // 卡牌按钮预制体
    [SerializeField] private Button cardButtonPrefab;

    // 时间控制器
    private TimeController timeController;

    // 保存生成的所有卡牌按钮
    private readonly List<Button> buttons = new List<Button>();

    // 记录每张牌是否已经翻开
    private bool erupting;
    private bool[] revealed;
    private float[] outcomes;
    private float lastOutcome;
    private bool hasLastOutcome;
    [SerializeField] private AInteractionGate interactionGate;

    // 是否禁止继续翻牌
    private bool locked;

    // 是否已经发送结束当天请求
    private bool dayEndSent;

    // 供其他系统查询当天是否已经结束。
    public bool IsDayEnded => dayEndSent;

    // 牌阵是否完成初始化
    private bool boardInitialized;

    // 翻牌成功事件，向其他系统发送涨跌百分比
    [SerializeField] private MarketEventController marketEvents;
    public event Action<float> CardRevealed;

    // 结束当天事件
    public event Action DayEndRequested;

    // 获取同一对象上的时间控制器
    private void Awake()
    {
        timeController = GetComponent<TimeController>();
    }

    // 游戏开始时初始化牌阵
    private void Start()
    {
        if (!boardInitialized) ResetBoard();
    }

    // 重新生成牌阵，用于开始新的一天
    public void ResetBoard()
    {
        // 检查必要的组件和预制体是否已经绑定
        if (gridParent == null || cardButtonPrefab == null ||
            timeController == null)
        {
            Debug.LogError("CardBoard: missing references.");
            return;
        }
        ExitSelectionMode();
        // 重置牌阵状态
        boardInitialized = true;
        locked = false;
        dayEndSent = false;

        // 删除之前生成的卡牌
        foreach (Button b in buttons)
        {
            if (b == null) continue;

            b.gameObject.SetActive(false);
            Destroy(b.gameObject);
        }

        buttons.Clear();

        // 根据牌阵大小创建翻牌状态数组
        int n = Mathf.Max(1, boardSize);
        revealed = new bool[n * n];
        outcomes = new float[n * n];
        hasLastOutcome = false;

        // 获取网格布局组件
        GridLayoutGroup layout =
            gridParent.GetComponent<GridLayoutGroup>();

        if (layout != null)
        {
            // 设置固定列数
            layout.constraint =
                GridLayoutGroup.Constraint.FixedColumnCount;

            layout.constraintCount = n;

            // 计算每张卡牌可以使用的宽度和高度
            float w = gridParent.rect.width -
                layout.padding.horizontal - (n - 1) * layout.spacing.x;

            float h = gridParent.rect.height -
                layout.padding.vertical - (n - 1) * layout.spacing.y;

            // 根据容器大小自动调整卡牌尺寸
            float cell = Mathf.Max(1f, Mathf.Min(w / n, h / n));

            // 限制卡牌最大尺寸，同时保留自动适配能力。
            if (!useConfiguredCellSize) layout.cellSize = new Vector2(
                Mathf.Min(cell, 80f),
                Mathf.Min(cell, 90f)
            );
        }

        // 生成 n×n 张卡牌
        for (int i = 0; i < revealed.Length; i++)
        {
            // 保存当前卡牌编号
            int index = i;

            // 根据预制体创建卡牌按钮
            Button b = Instantiate(cardButtonPrefab, gridParent);

            // 获取卡牌上的文字
            TMP_Text label = b.GetComponentInChildren<TMP_Text>();

            // 未翻开的卡牌显示问号
            if (label != null) label.text = Kurumi.Core.CardMarks.Describe(i);

            // 允许玩家点击
            b.interactable = true;

            // 为每张卡牌绑定对应的翻牌方法
            b.onClick.AddListener(() => RevealCard(index));

            // 将卡牌保存到按钮列表
            buttons.Add(b);
        }
    }

    // 玩家点击卡牌后执行
    // ===== 标记道具：选牌模式 =====
    // ================= 印记选择模式 =================

    public bool SelectionMode { get; private set; }

    private Action<int> selectionCallback;

    // 进入选择模式。
    public bool EnterSelectionMode(
        Action<int> onPick,
        Func<int, bool> validTarget = null)
    {
        if (SelectionMode ||
            !boardInitialized ||
            !isActiveAndEnabled ||
            locked ||
            dayEndSent ||
            revealed == null ||
            onPick == null ||
            !interactionGate ||
            !interactionGate.CanAct)
            return false;

        // 至少存在一张可用卡牌。
        bool hasTarget = false;

        for (int i = 0; i < revealed.Length; i++)
        {
            if (revealed[i])
                continue;

            if (validTarget == null || validTarget(i))
            {
                hasTarget = true;
                break;
            }
        }

        if (!hasTarget)
            return false;

        selectionCallback = onPick;
        SelectionMode = true;

        RefreshSelectionCards();

        return true;
    }

    // 退出选择模式。
    public void ExitSelectionMode()
    {
        SelectionMode = false;
        selectionCallback = null;

        RefreshSelectionCards();
    }

    // 恢复牌阵正常状态。
    private void RefreshSelectionCards()
    {
        if (revealed == null)
            return;

        for (int i = 0; i < buttons.Count; i++)
        {
            if (i >= revealed.Length)
                break;

            Button b = buttons[i];

            if (b == null)
                continue;

            b.interactable =
                !locked &&
                !dayEndSent &&
                !revealed[i];

            TMP_Text label =
                b.GetComponentInChildren<TMP_Text>();

            if (label != null && !revealed[i])
            {
                label.text =
                    Kurumi.Core.CardMarks.Describe(i);
            }
        }
    }

    // 窗口切换、终局等情况下自动取消选择。
    private void Update()
    {
        if (!SelectionMode)
            return;

        if (!interactionGate ||
            !interactionGate.CanEnter ||
            locked ||
            dayEndSent ||
            GameSession.IsOver ||
            GameResultPanel.AnyShown)
        {
            ExitSelectionMode();
        }
    }

    // 统一计算单张卡牌的涨跌及印记效果。
    private float ResolveFlipPercent(int index)
    {
        bool allIn = Kurumi.Core.GameMode.IsAllIn;

        int chanceBonus = allIn
            ? Kurumi.Core.CardMarks.ChanceBonus(index)
            : 0;

        // 市场事件与印记概率共同参与抽取。
        float percent = marketEvents.RollPercent(
            chanceBonus);

        // 保留原有特殊事件、道具及强制涨跌效果。
        percent = Kurumi.Core.AllModeEffects
            .AdjustFlipPercent(percent);

        if (allIn)
        {
            // 三角印记放大涨跌幅。
            percent *= Kurumi.Core.CardMarks
                .MagnitudeFactor(index);

            // 方块印记阻止下跌。
            if (percent < 0f &&
                Kurumi.Core.CardMarks.TryBlockDrop(index))
            {
                percent = 0f;
            }

            // 结算美元及星星印记。
            Kurumi.Core.CardMarks.SettleExtras(index);
        }

        // 记录最终翻牌结果。
        Kurumi.Core.AllModeEffects.OnFlip(percent);

        return percent;
    }

    private void RevealCard(int index)
    {
        // 检查牌阵是否锁定、编号是否有效、卡牌是否翻开
        if (!isActiveAndEnabled || !interactionGate || !interactionGate.CanEnter ||
            locked || revealed == null ||
            index < 0 || index >= revealed.Length || revealed[index])
            return;

        if (SelectionMode)
        {
            selectionCallback?.Invoke(index);
            return;
        }

        if (timeController.Remaining < 1)
        {
            RequestEndDay();
            return;
        }

        // 使用点击瞬间的市场参数。扣时期间的节点切换只影响后续牌。
        if (!marketEvents || !marketEvents.isActiveAndEnabled)
        {
            Debug.LogError("未绑定正式市场控制器，禁止翻牌。", this);
            return;
        }
        if (!Kurumi.Core.AllModeEffects.CanFlip)
        {
            SettlementToast.Notify("今天被事件限制，翻不了牌。", false);
            return;
        }

        float percent = 0f;

        // 成功扣除行动时间后才计算并应用印记。
        if (!timeController.TrySpend(
            1,
            () =>
            {
                percent = ResolveFlipPercent(index);
            }))
        {
            return;
        }
        revealed[index] = true;
        outcomes[index] = lastOutcome = percent;
        hasLastOutcome = true;

        // 获取当前点击的卡牌
        Button b = buttons[index];

        // 已翻开的卡牌禁止再次点击
        b.interactable = false;

        // 将问号替换为涨跌百分比
        TMP_Text label = b.GetComponentInChildren<TMP_Text>();

        if (label != null) label.text = FormatPercent(percent);
        // 只有业务翻牌成功才播放翻面，失败不能只翻外观。
        b.GetComponent<GH.Game.UI.CardFaceFlip>()?.RevealAfterCommit();
        if (AudioManager.Instance != null) AudioManager.Instance.PlayCardFlip();

        // 通知其他系统本次翻牌的涨跌结果
        CardRevealed?.Invoke(percent);

        // 爆裂黎明：连带翻开上下左右各一张（只扩散一层，不再递归）
        SpreadEruption(index);
        if (GameSession.IsOver || GameResultPanel.AnyShown)
            return;
        if (marketEvents && marketEvents.isActiveAndEnabled)
            marketEvents.AfterSuccessfulFlip();


        // 先通知股票涨跌，再通知日终
        if (timeController.Remaining == 0) RequestEndDay();
    }

    // 爆裂黎明：连带翻开上下左右各一张（只一层）
    private void SpreadEruption(int index)
    {
        if (!Kurumi.Core.AllModeEffects.EruptionActive) return;
        if (erupting || revealed == null || revealed.Length == 0) return;
        if (!marketEvents || !marketEvents.isActiveAndEnabled) return;

        int size = Mathf.RoundToInt(Mathf.Sqrt(revealed.Length));
        if (size <= 0) return;

        int row = index / size;
        int col = index % size;

        erupting = true;
        try
        {
            RevealNeighbour(row > 0 ? index - size : -1);
            RevealNeighbour(row < size - 1 ? index + size : -1);
            RevealNeighbour(col > 0 ? index - 1 : -1);
            RevealNeighbour(col < size - 1 ? index + 1 : -1);
        }
        finally
        {
            erupting = false;
        }
    }

    private void RevealNeighbour(int target)
    {
        // 本局已经结束时停止连带翻牌。
        if (GameSession.IsOver ||
            GameResultPanel.AnyShown)
            return;

        if (revealed == null ||
            target < 0 ||
            target >= revealed.Length ||
            revealed[target])
            return;

        if (buttons == null ||
            target >= buttons.Count)
            return;

        Button b = buttons[target];

        if (b == null)
            return;

        // 连带翻牌不额外消耗行动时间，
        // 但正常执行全部印记效果。
        float percent = ResolveFlipPercent(target);

        revealed[target] = true;
        outcomes[target] = lastOutcome = percent;
        hasLastOutcome = true;

        b.interactable = false;

        TMP_Text label =
            b.GetComponentInChildren<TMP_Text>();

        if (label != null)
            label.text = FormatPercent(percent);

        b.GetComponent<GH.Game.UI.CardFaceFlip>()
            ?.RevealAfterCommit();

        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayCardFlip();

        CardRevealed?.Invoke(percent);
    }

    // 将涨跌数值转换为百分比文字
    private static string FormatPercent(float p)
    {
        return p > 0 ? $"+{p:0.#}%" : $"{p:0.#}%";
    }

    // 锁定牌阵，禁止继续翻牌
    public void LockBoard()
    {
        locked = true;

        ExitSelectionMode();

        foreach (Button b in buttons)
        {
            if (b != null)
                b.interactable = false;
        }
    }

    // 请求结束当天
    public void RequestEndDay()
    {
        if (GameSession.IsOver || GameResultPanel.AnyShown)
            return;
        // 防止重复发送结束请求
        if (dayEndSent) return;

        dayEndSent = true;

        // 先锁定所有卡牌
        LockBoard();

        // 通知其他系统执行每日结算
        DayEndRequested?.Invoke();


    }
}