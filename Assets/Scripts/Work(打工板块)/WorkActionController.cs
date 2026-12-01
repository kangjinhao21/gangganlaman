using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class WorkActionController : MonoBehaviour
{
    // 时间、牌桌及桌面控制器引用。
    [SerializeField] private TimeController clock;
    [SerializeField] private CardBoardController board;
    [SerializeField] private CanvasGroup desktopGroup;

    // 打工窗口及相关 UI。
    [SerializeField] private GameObject workOverlay;
    [SerializeField] private Button workButton, cancelButton;
    [SerializeField] private TMP_Text workStatus;
    [SerializeField] private Slider workProgress;

    // 独立测试模式，不修改真实资金。
    [SerializeField] private bool testMode;

    // 打工基础配置。
    [Min(1)][SerializeField] private int workCost = 3;
    [Min(1)][SerializeField] private int wage = 50;
    [Min(1)][SerializeField] private int dailyLimit = 2;
    [Min(0.1f)][SerializeField] private float visualSeconds = 1.5f;

    // 今日打工次数及模拟累计收入。
    private int usedToday, testIncome;

    // 窗口、日终、执行及异常状态。
    private bool opened, dayEnded, busy, faulted;
    private bool ready, bound, completed;

    // 当前运行的打工协程。
    private Coroutine job;

    // 供 B 接入打工资格检查及工资发放。
    private Func<bool> canWork;
    private Action<int> creditWage;

    // 绑定正式经济系统。
    public void BindWorkHandler(Func<bool> check, Action<int> credit)
    {
        canWork = check;
        creditWage = credit;

        if (bound) Refresh();
    }

    // 初始化并检查必要引用。
    private void Awake()
    {
        if (!clock || !board || !desktopGroup || !workOverlay ||
            !workButton || !cancelButton ||
            !workStatus || !workProgress)
        {
            Debug.LogError("Work: missing references.", this);
            enabled = false;
            return;
        }

        workOverlay.SetActive(false);
        ready = true;
    }

    // 监听时间变化、换日和日终事件。
    private void OnEnable()
    {
        if (!ready || bound) return;

        clock.TimeChanged += OnTimeChanged;
        clock.DayStarted += OnDayStarted;
        board.DayEndRequested += OnDayEnded;

        bound = true;
    }

    // 游戏开始时刷新界面。
    private void Start()
    {
        if (ready) Refresh();
    }

    // 组件停用时解除监听并关闭窗口。
    private void OnDisable()
    {
        if (!bound) return;

        clock.TimeChanged -= OnTimeChanged;
        clock.DayStarted -= OnDayStarted;
        board.DayEndRequested -= OnDayEnded;

        bound = false;

        AbortVisual();
        HideWork();

        workButton.interactable = false;
    }

    // 时间变化后重新检查打工资格。
    private void OnTimeChanged(int remaining)
    {
        Refresh();
    }

    // 当天结束后禁止继续打工。
    private void OnDayEnded()
    {
        dayEnded = true;

        AbortVisual();
        HideWork();
        Refresh();
    }

    // 进入次日，重置每日打工次数。
    private void OnDayStarted()
    {
        AbortVisual();

        usedToday = 0;
        dayEnded = false;

        HideWork();
        Refresh();
    }

    // 停止尚未完成的进度演出。
    private void AbortVisual()
    {
        if (job != null) StopCoroutine(job);

        job = null;
        busy = false;
    }

    // 退出打工窗口，打工期间禁止退出。
    public void CloseWork()
    {
        if (busy) return;

        HideWork();

        if (bound) Refresh();
    }

    // 隐藏打工窗口并恢复桌面交互。
    private void HideWork()
    {
        if (!opened) return;

        opened = false;
        workOverlay.SetActive(false);

        desktopGroup.interactable = true;
        desktopGroup.blocksRaycasts = true;
    }

    // 检查是否满足打工条件。
    private bool Eligible()
    {
        return !dayEnded && !faulted &&
            workCost > 0 && wage > 0 &&
            dailyLimit > 0 && usedToday < dailyLimit &&
            clock.Remaining >= workCost &&
            (testMode ||
            (canWork != null && creditWage != null && canWork()));
    }

    // 刷新打工按钮、退出按钮及状态文字。
    private void Refresh()
    {
        workButton.interactable = !opened && !busy && Eligible();
        cancelButton.interactable = opened && !busy;

        workStatus.text =
            $"耗时：{workCost} 格 工资：{wage} 元\n" +
            $"今日次数：{usedToday}/{dailyLimit}";

        // 测试模式下显示模拟收入。
        if (testMode)
            workStatus.text += $"\n 累计收入：{testIncome} 元";

        if (faulted)
            workStatus.text += "\n 入账异常，请重开测试";
        else if (busy)
            workStatus.text += "\n 打工中…";
        else if (completed)
            workStatus.text += "\n 打工完成";
    }

    // 点击主页面打工按钮，自动开始打工。
    public void OpenWork()
    {
        // 防止重复执行或在不可操作状态下打工。
        if (!isActiveAndEnabled || !ready || opened || busy ||
            !desktopGroup.interactable ||
            !desktopGroup.blocksRaycasts ||
            !Eligible())
            return;

        opened = true;
        busy = true;
        completed = false;

        // 锁定桌面，防止同时进行其他操作。
        desktopGroup.interactable = false;
        desktopGroup.blocksRaycasts = false;

        // 显示打工窗口并初始化进度。
        workProgress.value = 0f;
        workOverlay.SetActive(true);

        Refresh();

        // 自动启动打工协程。
        job = StartCoroutine(PerformWork());
    }

    // 播放打工进度，并在演出结束后结算。
    private IEnumerator PerformWork()
    {
        float elapsed = 0f;

        // 根据现实时间逐帧更新进度条。
        while (elapsed < visualSeconds)
        {
            yield return null;

            elapsed += Time.unscaledDeltaTime;

            workProgress.value =
                Mathf.Clamp01(elapsed / visualSeconds);
        }

        job = null;

        try
        {
            // 再次检查资格，成功后扣除行动时间。
            if (Eligible() && clock.TrySpend(workCost))
            {
                CompleteWork();
            }
            else
            {
                Debug.LogWarning("Work: eligibility changed.", this);
                HideWork();
            }
        }
        catch (Exception e)
        {
            // 出现异常时阻止后续打工。
            faulted = true;
            Debug.LogException(e, this);
            HideWork();
        }
        finally
        {
            // 结束执行状态，恢复退出功能。
            busy = false;
            Refresh();
        }
    }

    // 发放工资、记录次数并处理日终。
    private void CompleteWork()
    {
        // 独测时记录模拟工资，正式联调时写入真实资金。
        if (testMode)
            testIncome += wage;
        else
            creditWage(wage);

        usedToday++;
        completed = true;

        workProgress.value = 1f;

        // 必须先发放工资，再触发日终结算。
        if (clock.Remaining == 0)
        {
            HideWork();
            board.RequestEndDay();
        }
    }
}