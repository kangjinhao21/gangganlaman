using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 四个独立窗口共用一个控制器，每次打开生成连续文章列表。
public partial class InformationWindowController : MonoBehaviour
{
    [Header("Shared")]
    [SerializeField] private TimeController timeController;
    [SerializeField] private CardBoardController cardBoard;
    [SerializeField] private CanvasGroup desktopGroup;
    [Header("Channels")]
    [SerializeField] private InformationReaderView news, chat, mail, dm;

    [SerializeField] private AInteractionGate interactionGate;
    [SerializeField] private MarketEventController market;
    private InformationReaderView[] views;
    private InformationReaderView active;
    private int day = 1;
    private bool dayEnded, ready, bound;

    // 本日剩余免费阅读次数。
    private int freeReadsLeft;

    // 本日累计减免格数。
    private int waivedToday;

    // 今日是否已经激活高速网络。
    private bool networkUsedToday;

    // 今日是否已经激活临时订阅会员。
    private bool membershipUsedToday;

    // 记录今天是否使用过谣言鉴别器。
    private bool rumorUsedToday;

    // 每一条生成的文章独立保存数据引用。
    private class Row
    {
        public InformationPage data;
        public InformationArticleView ui;
    }
    private readonly List<Row> rows = new List<Row>();
    // 结算界面通过此属性判断玩家是否还在阅读。
    public bool IsReading => active != null;
    public event System.Action ReadingClosed;

    // 检查四个渠道各自的引用，随后隐藏窗口和模板。
    private void Awake()
    {
        views = new[] { news, chat, mail, dm };
        if (!interactionGate || !market || !timeController || !cardBoard || !desktopGroup ||
            !news || !chat || !mail || !dm ||
            news == chat || news == mail || news == dm ||
            chat == mail || chat == dm || mail == dm)
        {
            Debug.LogError("Information: invalid shared references.", this);
            enabled = false;
            return;
        }
        foreach (var v in views)
        {
            if (!v.IsConfigured() ||
                v.gameObject == desktopGroup.gameObject ||
                v.transform.IsChildOf(desktopGroup.transform))
            {
                Debug.LogError("Information: invalid reader view.", v);
                enabled = false;
                return;
            }
        }
        foreach (var v in views)
        {
            for (int i = 0; i < v.pages.Length; i++)
            {
                var item = v.pages[i];
                // Older scene-authored articles predate stable keys required by save/selection.
                if (string.IsNullOrEmpty(item.pageKey))
                    item.pageKey = "initial/channel/" + System.Array.IndexOf(views, v) + "/" + i;
                item.ResetRuntime();
            }
            v.articleTemplate.gameObject.SetActive(false);
            v.gameObject.SetActive(false);
        }
        ready = true;
    }

    // 启用时绑定入口、退出和时间事件。
    private void OnEnable()
    {
        if (!ready || bound) return;
        news.entryButton.onClick.AddListener(OpenNews);
        chat.entryButton.onClick.AddListener(OpenChat);
        mail.entryButton.onClick.AddListener(OpenMail);
        dm.entryButton.onClick.AddListener(OpenDM);
        foreach (var v in views)
            v.returnButton.onClick.AddListener(CloseWindow);
        timeController.TimeChanged += OnTimeChanged;
        cardBoard.DayEndRequested += OnDayEnded;
        interactionGate.StateChanged += RefreshEntries;
        bound = true;
    }
    // 首帧根据剩余时间决定各入口能否点击。
    private void Start()
    {
        RefreshEntries();
    }

    // 检查是否可以激活信息减时道具。
    public bool CanActivateInfoDiscount(int itemId)
    {
        if (!isActiveAndEnabled || !ready || dayEnded ||
            !interactionGate.CanAct || timeController.Remaining <= 0 ||
            freeReadsLeft > 0 || waivedToday >= 2)
            return false;

        // 高速网络，第 1 天解锁。
        if (itemId == 2)
            return !networkUsedToday;

        // 临时订阅会员，第 2 天解锁。
        if (itemId == 8)
            return day >= 2 && !membershipUsedToday;

        return false;
    }

    // 激活信息减时道具。
    public bool TryActivateInfoDiscount(int itemId)
    {
        if (!CanActivateInfoDiscount(itemId))
            return false;

        int uses;

        if (itemId == 2)
        {
            networkUsedToday = true;
            uses = 1;
        }
        else
        {
            membershipUsedToday = true;
            uses = 2;
        }

        freeReadsLeft = Mathf.Min(uses, 2 - waivedToday);

        return true;
    }

    // 兼容原入口；B 可使用 TryIdentifySelectedRumor，不需自己保存文章引用。
    public bool TryIdentifyRumor(InformationPage item, out bool judgedTrue)
    {
        judgedTrue = false;
        if (!CanIdentify(item)) return false;
        bool correct = UnityEngine.Random.value < 0.8f;
        judgedTrue = correct ? item.sourceIsTrue : !item.sourceIsTrue;
        item.hasJudgment = true;
        item.judgedTrue = judgedTrue;
        rumorUsedToday = true;
        RefreshRows();
        return true;
    }

    private void OpenNews() { Open(news); }
    private void OpenChat() { Open(chat); }
    private void OpenMail() { Open(mail); }
    private void OpenDM() { Open(dm); }

    private void Open(InformationReaderView view)
    {
        // 检查是否允许进入阅读窗口。
        if (dayEnded || active || !interactionGate.CanEnter || !desktopGroup.interactable ||
            timeController.Remaining <= 0)
            return;

        // 判断是否使用免费阅读额度。
        bool useFreeRead = freeReadsLeft > 0 && waivedToday < 2;

        if (!interactionGate.TryOpen(this)) return;
        // 没有免费额度时正常扣时；打开失败释放本次锁。
        if (!Kurumi.Core.GameMode.IsAllIn && !useFreeRead && !timeController.TrySpend(1))
        { interactionGate.Close(this); return; }
        active = view;
        view.gameObject.SetActive(true);

        // 窗口打开后消耗免费阅读额度。
        if (useFreeRead)
        {
            freeReadsLeft--;
            waivedToday++;


        }

        // 只生成已经到达显示日期的文章。
        // 新消息排最前：从末尾往前生成，最后到达的那条落在列表顶部。
        for (int i = view.pages.Length - 1; i >= 0; i--)
        {
            var item = view.pages[i];
            if (item.firstDay <= day) AddRow(item);
        }
        if (rows.Count == 0) AddRow(null);
        RefreshRows(true);
        UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
        MarkVisible();
        EndIfEmpty();
    }

    private void AddRow(InformationPage item)
    {
        // 从隐藏的模板复制一篇独立文章，引用随副本重映射。
        var ui = Instantiate(active.articleTemplate,
                             active.scrollRect.content, false);
        var row = new Row { data = item, ui = ui };
        rows.Add(row);
        ui.gameObject.SetActive(true);
        ui.Selected += () => SelectArticle(row);
        RenderRow(row);
    }

    // 把文章数据显示到当前副本中。
    private void RenderRow(Row row)
    {
        var ui = row.ui;
        var item = row.data;
        if (item == null)
        {
            ui.titleText.text = active.channelTitle;
            ui.bodyText.text = "暂无消息";
            return;
        }
        ui.titleText.text = (item.pageKey == selectedPageKey ? "【已选择】" : "") +
            active.channelTitle + "｜" + item.title;
        ui.bodyText.text = (item.body ?? "")
    .Replace("／", "\n")
    .Replace(" / ", "\n");
        if (item.hasJudgment)
            ui.bodyText.text += "\n\n鉴别结果：" + (item.judgedTrue ? "倾向为真" : "倾向为假") + "（可能判断错误）";
    }

    private void RefreshRows(bool resetScroll = false)
    {
        if (!active) return;
        var scroll = active.scrollRect;
        // 更新内容时尽量保持阅读位置，只有重新进入才回到顶部。
        float y = scroll.content.anchoredPosition.y;
        foreach (var row in rows) RenderRow(row);
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
        Canvas.ForceUpdateCanvases();
        scroll.StopMovement();
        if (resetScroll) scroll.verticalNormalizedPosition = 1f;
        else
        {
            float maxY = Mathf.Max(0, scroll.content.rect.height -
                                     scroll.viewport.rect.height);
            Vector2 pos = scroll.content.anchoredPosition;
            pos.y = Mathf.Clamp(y, 0, maxY);
            scroll.content.anchoredPosition = pos;
        }
    }

    // 已读定义为文章首次有一部分进入视口，不等于实际读完。
    private void LateUpdate() { MarkVisible(); }
    private void MarkVisible()
    {
        if (!active) return;
        RectTransform viewport = active.scrollRect.viewport;
        Rect rect = viewport.rect;
        foreach (var row in rows)
        {
            if (row.data == null || row.data.isRead || !row.ui) continue;
            Bounds b = RectTransformUtility.CalculateRelativeRectTransformBounds(
                viewport, row.ui.transform);
            if (b.size.y > 0 && b.max.y > rect.yMin &&
                b.min.y < rect.yMax && b.max.x > rect.xMin &&
                b.min.x < rect.xMax)
            {
                row.data.isRead = true;

            }
        }
    }

    // 进入渠道恰好用完时间时，通知牌桌结束当天。
    private void EndIfEmpty()
    {
        if (timeController.Remaining == 0) cardBoard.RequestEndDay();
    }
    // 时间变化时刷新入口的可用状态。
    private void OnTimeChanged(int remaining)
    {
        RefreshEntries();
        RefreshRows();
    }
    // 进入次日后关闭旧窗口，重新开放可用入口。
    public void BeginDayFromMarket(int date)
    {
        // 由市场在晨间发布前统一调用，避免订阅顺序清掉刚生成的新邮件。
        if (date <= day) return;
        day = date;
        dayEnded = false;

        // 重置每日减免额度及激活资格。
        freeReadsLeft = 0;
        waivedToday = 0;
        networkUsedToday = false;
        membershipUsedToday = false;

        // 进入次日后恢复谣言鉴别器使用资格。
        rumorUsedToday = false;
        reportUsedToday = false;
        pendingMail.RemoveAll(x => !x.keepAcrossDays);

        CloseWindow();
        RefreshEntries();
    }
    // 日终时锁定操作，当前窗口仍可继续阅读。
    private void OnDayEnded()
    {
        dayEnded = true;

        // 清除当天未使用的免费次数。
        freeReadsLeft = 0;

        RefreshEntries();
        RefreshRows();
    }
    private void RefreshEntries()
    {
        bool canEnter = !dayEnded && interactionGate.CanAct && timeController.Remaining > 0;
        foreach (var v in views) v.entryButton.interactable = canEnter;
    }
    private void CloseWindow()
    {
        if (!active) return;
        Button opener = active.entryButton;
        // 先隐藏再销毁副本；原模板和原文章数据保留。
        foreach (var row in rows)
        {
            row.ui.gameObject.SetActive(false);
            Destroy(row.ui.gameObject);
        }
        rows.Clear();
        active.gameObject.SetActive(false);
        active = null;
        interactionGate.Close(this);
        RefreshEntries();
        if (opener.interactable) opener.Select();
        if (!interactionGate.IsRestoring) ReadingClosed?.Invoke();
    }
    // 停用时解除监听，避免再次启用时重复响应点击。
    private void OnDisable()
    {
        if (!bound) return;
        news.entryButton.onClick.RemoveListener(OpenNews);
        chat.entryButton.onClick.RemoveListener(OpenChat);
        mail.entryButton.onClick.RemoveListener(OpenMail);
        dm.entryButton.onClick.RemoveListener(OpenDM);
        foreach (var v in views)
            v.returnButton.onClick.RemoveListener(CloseWindow);
        timeController.TimeChanged -= OnTimeChanged;
        cardBoard.DayEndRequested -= OnDayEnded;
        interactionGate.StateChanged -= RefreshEntries;
        bound = false;
        CloseWindow();
    }
}
