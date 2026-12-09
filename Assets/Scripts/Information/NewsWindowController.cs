using UnityEngine;
using UnityEngine.UI;

public class NewsWindowController : MonoBehaviour
{
    // 引用已有的时间控制器
    [SerializeField] private TimeController timeController;

    // 引用已有的翻牌控制器
    [SerializeField] private CardBoardController cardBoard;

    // 控制桌面 UI 是否可以交互
    [SerializeField] private CanvasGroup desktopGroup;

    // 新闻阅读窗口及遮罩
    [SerializeField] private GameObject newsOverlay;

    // 打开新闻网的按钮
    [SerializeField] private Button newsButton;

    // 关闭新闻窗口的返回按钮
    [SerializeField] private Button returnButton;

    // 记录当天是否已经结束
    private bool dayEnded;

    // 初始化时检查引用并隐藏新闻窗口
    private void Awake()
    {
        // 检查 Inspector 中的六个引用是否完整
        if (timeController == null || cardBoard == null || desktopGroup == null ||
            newsOverlay == null || newsButton == null || returnButton == null)
        {
            Debug.LogError("NewsWindow: missing Inspector reference.", this);

            // 引用缺失时禁用脚本
            enabled = false;
            return;
        }

        // 游戏开始时隐藏新闻窗口
        newsOverlay.SetActive(false);
    }

    // 脚本启用时注册按钮和事件监听
    private void OnEnable()
    {
        // 点击新闻按钮时打开窗口
        newsButton.onClick.AddListener(OpenNews);

        // 点击返回按钮时关闭窗口
        returnButton.onClick.AddListener(CloseNews);

        // 监听当天结束事件
        cardBoard.DayEndRequested += OnDayEnded;

        // 监听剩余时间变化
        timeController.TimeChanged += OnTimeChanged;
    }

    // 游戏开始时更新新闻入口状态
    private void Start()
    {
        UpdateEntry();
    }

    // 打开新闻网
    private void OpenNews()
    {
        // 当天结束、窗口已打开或时间不足时禁止进入
        if (dayEnded || newsOverlay.activeSelf) return;
        if (!Kurumi.Core.GameMode.IsAllIn && !timeController.TrySpend(1))
            return;

        // 禁止操作新闻窗口下方的桌面 UI
        desktopGroup.interactable = false;
        desktopGroup.blocksRaycasts = false;

        // 显示新闻窗口
        newsOverlay.SetActive(true);

        // 将 UI 选择焦点移到返回按钮
        returnButton.Select();

        // 最后一格用于读新闻：先打开阅读层，再通知当天结束
        if (timeController.Remaining == 0)
            cardBoard.RequestEndDay();
    }

    // 关闭新闻网并返回桌面
    private void CloseNews()
    {
        // 窗口未打开时不执行
        if (!newsOverlay.activeSelf)
            return;

        // 隐藏新闻窗口
        newsOverlay.SetActive(false);

        // 恢复桌面 UI 的交互
        desktopGroup.interactable = true;
        desktopGroup.blocksRaycasts = true;

        // 根据剩余时间和日终状态更新新闻按钮
        UpdateEntry();

        // 新闻按钮可用时恢复选择焦点
        if (newsButton.interactable)
            newsButton.Select();
    }

    // 收到当天结束事件时执行
    private void OnDayEnded()
    {
        // 标记当天结束
        dayEnded = true;

        // 禁止再次进入新闻网
        UpdateEntry();
    }

    // 剩余时间变化时执行
    private void OnTimeChanged(int remaining)
    {
        // 时间重新补满时，判断是否进入了新的一天
        if (dayEnded && remaining == timeController.DailyMax)
        {
            // 恢复当天状态
            dayEnded = false;

            // 关闭可能仍然打开的新闻窗口
            CloseNews();
        }

        // 刷新新闻入口是否可点击
        UpdateEntry();
    }

    // 根据当前游戏状态更新新闻按钮
    private void UpdateEntry()
    {
        // 当天未结束且还有时间时，允许进入新闻网
        newsButton.interactable = !dayEnded && timeController.Remaining > 0;
    }

    // 脚本禁用时清理事件监听和界面状态
    private void OnDisable()
    {
        // 移除新闻按钮的点击监听
        if (newsButton != null)
            newsButton.onClick.RemoveListener(OpenNews);

        // 移除返回按钮的点击监听
        if (returnButton != null)
            returnButton.onClick.RemoveListener(CloseNews);

        // 取消当天结束事件监听
        if (cardBoard != null)
            cardBoard.DayEndRequested -= OnDayEnded;

        // 取消时间变化事件监听
        if (timeController != null)
            timeController.TimeChanged -= OnTimeChanged;

        // 隐藏新闻窗口
        if (newsOverlay != null)
            newsOverlay.SetActive(false);

        // 恢复桌面 UI 的交互
        if (desktopGroup != null)
        {
            desktopGroup.interactable = true;
            desktopGroup.blocksRaycasts = true;
        }
    }
}