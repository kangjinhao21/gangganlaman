using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public partial class InformationWindowController
{
    [Serializable]
    private class PendingMail
    {
        public InformationPage page;
        public int left;
        public bool keepAcrossDays;
    }

    private readonly List<PendingMail> pendingMail = new List<PendingMail>();
    private string selectedPageKey;
    private bool reportUsedToday;

    // 发布四个渠道的信息，保留基础邮件延迟机制。
    public void Publish(int date, string id, string headline, string[] messages,
        bool? sourceTruth = null, EventPresentationCatalog.Entry extra = null)
    {
        if (!ready || messages == null || messages.Length != 4) return;

        for (int i = 0; i < 4; i++)
        {
            string text = messages[i];

            if (string.IsNullOrWhiteSpace(text) ||
                text.Trim() == "0" ||
                text.Trim() == "—") continue;

            string key = id + "/channel/" + i;

            if (FindPage(key) != null ||
                pendingMail.Exists(x => x.page.pageKey == key)) continue;

            var page = new InformationPage
            {
                pageKey = key,
                eventId = id,
                firstDay = date,
                title = headline,
                body = text,
                hasTruthSource = sourceTruth.HasValue,
                sourceIsTrue = sourceTruth.GetValueOrDefault(),
            };

            if (i == 2 && extra != null && extra.mailDelaySlots > 0)
                pendingMail.Add(new PendingMail
                {
                    page = page,
                    left = extra.mailDelaySlots,
                    keepAcrossDays = extra.keepWaitingAcrossDays
                });
            else
                AppendPage(i, page);
        }
    }

    private void AppendPage(int channel, InformationPage page)
    {
        var view = views[channel];
        int length = view.pages.Length;
        Array.Resize(ref view.pages, length + 1);
        view.pages[length] = page;
    }

    private InformationPage FindPage(string key)
    {
        if (string.IsNullOrEmpty(key) || views == null) return null;

        foreach (var view in views)
        {
            var page = Array.Find(view.pages, p => p.pageKey == key);
            if (page != null) return page;
        }

        return null;
    }

    // 仅由 MarketEventController 每消耗一格调用一次。
    public void AdvanceWaitingMail(int slots)
    {
        if (!ready || slots <= 0) return;

        for (int tick = 0; tick < slots; tick++)
        {
            for (int i = pendingMail.Count - 1; i >= 0; i--)
                pendingMail[i].left--;

            DeliverReadyMail();
        }
    }

    private void DeliverReadyMail()
    {
        for (int i = 0; i < pendingMail.Count;)
        {
            var waiting = pendingMail[i];

            if (waiting.left > 0)
            {
                i++;
                continue;
            }

            waiting.page.firstDay = day;
            AppendPage(2, waiting.page);
            pendingMail.RemoveAt(i);
        }
    }

    // 邮件加急功能已停用，暂时保留兼容接口。
    public bool CanExpediteSelectedMail() => false;

    public bool TryExpediteSelectedMail() => false;

    // 选择已发布的文章，供谣言鉴别器使用。
    private void SelectArticle(Row row)
    {
        if (row.data == null || !interactionGate.CanAct) return;

        selectedPageKey = row.data.pageKey;
        row.data.isRead = true;

        if (active.statusText)
            active.statusText.text = "已选择：" + row.data.title;

        RefreshRows();
    }

    private bool CanIdentify(InformationPage item)
    {
        return ready && isActiveAndEnabled &&
            interactionGate.CanAct && !dayEnded &&
            !rumorUsedToday && item != null &&
            item.isRead && item.hasTruthSource &&
            !item.hasJudgment &&
            ReferenceEquals(FindPage(item.pageKey), item);
    }

    public bool CanIdentifySelectedRumor()
        => CanIdentify(FindPage(selectedPageKey));

    public bool TryIdentifySelectedRumor(out bool judgedTrue)
        => TryIdentifyRumor(FindPage(selectedPageKey), out judgedTrue);

    // 行情报告：第2天起，每日最多使用一次。
    public bool CanShowMarketReport()
        => isActiveAndEnabled && ready &&
            interactionGate.CanAct && !dayEnded &&
            day >= 2 && !reportUsedToday &&
            market && market.ReportRuleConfigured;

    public bool TryShowMarketReport(out string text)
    {
        text = "";

        if (!CanShowMarketReport())
            return false;

        text = market.GetMarketReport();

        if (string.IsNullOrWhiteSpace(text))
            return false;

        reportUsedToday = true;

        return true;
    }

    public void CloseForRestore()
    {
        CloseWindow();
    }
}