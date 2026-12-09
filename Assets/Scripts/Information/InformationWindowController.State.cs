using System;
using System.Collections.Generic;

public partial class InformationWindowController
{
    [Serializable]
    public class PageState
    {
        public InformationPage data;
        public bool hasTruthSource, sourceIsTrue, isRead, hasJudgment, judgedTrue;
    }

    [Serializable]
    public class ChannelState
    {
        public List<PageState> pages = new List<PageState>();
    }

    [Serializable]
    public class MailState
    {
        public PageState page;
        public int left;
        public bool keepAcrossDays;
    }

    [Serializable]
    public class State
    {
        public int day, freeReadsLeft, waivedToday;
        public bool dayEnded, networkUsedToday, membershipUsedToday, rumorUsedToday;
        public bool reportUsedToday;
        public string selectedPageKey;
        public List<ChannelState> channels = new List<ChannelState>();
        public List<MailState> waiting = new List<MailState>();
    }

    private static PageState SavePage(InformationPage page) => new PageState
    {
        data = page,
        hasTruthSource = page.hasTruthSource,
        sourceIsTrue = page.sourceIsTrue,
        isRead = page.isRead,
        hasJudgment = page.hasJudgment,
        judgedTrue = page.judgedTrue
    };

    private static InformationPage LoadPage(PageState state)
    {
        var page = state.data;
        page.hasTruthSource = state.hasTruthSource;
        page.sourceIsTrue = state.sourceIsTrue;
        page.isRead = state.isRead;
        page.hasJudgment = state.hasJudgment;
        page.judgedTrue = state.judgedTrue;
        return page;
    }

    public State CaptureState()
    {
        var state = new State
        {
            day = day,
            dayEnded = dayEnded,
            freeReadsLeft = freeReadsLeft,
            waivedToday = waivedToday,
            networkUsedToday = networkUsedToday,
            membershipUsedToday = membershipUsedToday,
            rumorUsedToday = rumorUsedToday,
            reportUsedToday = reportUsedToday,
            selectedPageKey = selectedPageKey
        };

        foreach (var view in views)
        {
            var channel = new ChannelState();
            foreach (var page in view.pages)
                channel.pages.Add(SavePage(page));

            state.channels.Add(channel);
        }

        foreach (var mail in pendingMail)
        {
            state.waiting.Add(new MailState
            {
                page = SavePage(mail.page),
                left = mail.left,
                keepAcrossDays = mail.keepAcrossDays
            });
        }

        return state;
    }

    private static bool ValidatePage(PageState page, HashSet<string> keys)
    {
        if (page == null ||
            page.data == null ||
            string.IsNullOrEmpty(page.data.pageKey) ||
            !keys.Add(page.data.pageKey) ||
            page.data.firstDay < 1)
            return false;

        return true;
    }

    public bool ValidateState(State state)
    {
        return ValidateState(
            state, Kurumi.Core.GameMode.Selected);
    }

    public bool ValidateState(State state, int modeDays)
    {
        // 检查日期、每日额度及基础数据结构。
        if (!ready || state == null ||
            !AStageModeRules.IsValidDay(state.day, modeDays) ||
            state.freeReadsLeft < 0 || state.freeReadsLeft > 2 ||
            state.waivedToday < 0 || state.waivedToday > 2 ||
            state.freeReadsLeft + state.waivedToday > 2 ||
            state.channels == null ||
            state.channels.Count != 4 ||
            state.waiting == null)
            return false;

        // 当天结束后不能保留免费阅读额度。
        if (state.dayEnded && state.freeReadsLeft != 0)
            return false;

        // 所有文章与待收邮件共用唯一键检查。
        var keys = new HashSet<string>();

        // 记录已发布文章。
        var articleKeys = new HashSet<string>();

        foreach (var channel in state.channels)
        {
            if (channel == null || channel.pages == null)
                return false;

            foreach (var page in channel.pages)
            {
                if (!ValidatePage(page, keys))
                    return false;

                // 已鉴别文章必须有真假来源且已经阅读。
                if (page.hasJudgment &&
                    (!page.hasTruthSource || !page.isRead))
                    return false;

                articleKeys.Add(page.data.pageKey);
            }
        }

        foreach (var mail in state.waiting)
        {
            if (mail == null ||
                mail.left <= 0 ||
                !ValidatePage(mail.page, keys))
                return false;

            // 尚未到达的邮件不能已经阅读或鉴别。
            if (mail.page.isRead || mail.page.hasJudgment)
                return false;
        }

        // 检查选中的文章是否存在。
        if (!string.IsNullOrEmpty(state.selectedPageKey) &&
            !articleKeys.Contains(state.selectedPageKey))
            return false;

        return true;
    }

    public void RestoreState(State state)
    {
        RestoreState(
            state, Kurumi.Core.GameMode.Selected);
    }

    public void RestoreState(State state, int modeDays)
    {
        if (!ValidateState(state, modeDays))
            throw new ArgumentException("信息存档无效。");

        CloseWindow();

        day = state.day;
        dayEnded = state.dayEnded;
        freeReadsLeft = state.freeReadsLeft;
        waivedToday = state.waivedToday;
        networkUsedToday = state.networkUsedToday;
        membershipUsedToday = state.membershipUsedToday;
        rumorUsedToday = state.rumorUsedToday;
        reportUsedToday = state.reportUsedToday;
        selectedPageKey = state.selectedPageKey;

        for (int i = 0; i < 4; i++)
            views[i].pages = state.channels[i].pages.ConvertAll(LoadPage).ToArray();

        pendingMail.Clear();

        foreach (var item in state.waiting)
        {
            pendingMail.Add(new PendingMail
            {
                page = LoadPage(item.page),
                left = item.left,
                keepAcrossDays = item.keepAcrossDays
            });
        }

        // 不调用 Publish，也不消耗阅读额度。
    }

    public void RefreshAfterRestore()
    {
        RefreshEntries();
    }
}