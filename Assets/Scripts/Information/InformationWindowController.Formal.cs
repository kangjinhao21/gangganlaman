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
    private readonly List<string> pendingKeys = new List<string>();
    private string selectedPageKey, selectedMailKey;
    private bool mailAdvanceUsedToday, reportUsedToday;

    // 在原五个参数后追加配置参数，旧调用仍可编译。
    public void Publish(int date, string id, string headline, string[] messages,
        bool? sourceTruth = null, EventPresentationCatalog.Entry extra = null)
    {
        if (!ready || messages == null || messages.Length != 4) return;
        for (int i = 0; i < 4; i++)
        {
            string text = messages[i];
            if (string.IsNullOrWhiteSpace(text) || text.Trim() == "0" || text.Trim() == "—") continue;
            string key = id + "/channel/" + i;
            if (FindPage(key) != null || pendingMail.Exists(x => x.page.pageKey == key)) continue;
            var page = new InformationPage
            {
                pageKey = key, eventId = id, firstDay = date, title = headline, body = text,
                hasTruthSource = sourceTruth.HasValue, sourceIsTrue = sourceTruth.GetValueOrDefault(),
            };
            if (i == 2 && extra != null && extra.mailDelaySlots > 0)
                pendingMail.Add(new PendingMail { page = page, left = extra.mailDelaySlots,
                    keepAcrossDays = extra.keepWaitingAcrossDays });
            else AppendPage(i, page);
        }
        RefreshMailSelector();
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
    // 仅由 MarketEventController 每消耗一格调用一次，不另订阅 TimeSpent。
    public void AdvanceWaitingMail(int slots)
    {
        if (!ready || slots <= 0) return;
        for (int tick = 0; tick < slots; tick++)
        {
            for (int i = pendingMail.Count - 1; i >= 0; i--)
                pendingMail[i].left--;
            DeliverReadyMail();
        }
        RefreshMailSelector();
    }
    private void DeliverReadyMail()
    {
        for (int i = 0; i < pendingMail.Count;)
        {
            var waiting = pendingMail[i];
            if (waiting.left > 0) { i++; continue; }
            waiting.page.firstDay = day;
            AppendPage(2, waiting.page);
            pendingMail.RemoveAt(i);
        }
    }
    private void RefreshMailSelector()
    {
        if (!mail) return;
        pendingKeys.Clear();
        var labels = new List<string>();
        foreach (var item in pendingMail)
        {
            pendingKeys.Add(item.page.pageKey);
            labels.Add(item.left + "格|" + item.page.title);
        }
        if (!pendingKeys.Contains(selectedMailKey))
            selectedMailKey = pendingKeys.Count > 0 ? pendingKeys[0] : null;
        if (labels.Count == 0) labels.Add("暂无待收邮件");
        var dropdown = mail.pendingMailDropdown;
        // Keep the selected mail usable by the backpack even in scenes without a dropdown.
        if (!dropdown) return;
        dropdown.ClearOptions();
        dropdown.AddOptions(labels);
        dropdown.interactable = pendingKeys.Count > 0 && !dayEnded;
        dropdown.SetValueWithoutNotify(Mathf.Max(0, pendingKeys.IndexOf(selectedMailKey)));
        if (mail.statusText)
            mail.statusText.text = pendingMail.Count == 0 ? "暂无待收邮件" :
                "选择加急邮件";
    }
    private void SelectPendingMail(int index)
    {
        if (index >= 0 && index < pendingKeys.Count) selectedMailKey = pendingKeys[index];
    }
    public bool CanExpediteSelectedMail()
    {
        return isActiveAndEnabled && ready && interactionGate.CanAct && !dayEnded && !mailAdvanceUsedToday &&
            pendingMail.Exists(x => x.page.pageKey == selectedMailKey && x.left > 0);
    }
    public bool TryExpediteSelectedMail()
    {
        if (!CanExpediteSelectedMail()) return false;
        var target = pendingMail.Find(x => x.page.pageKey == selectedMailKey);
        target.left = Mathf.Max(0, target.left - 2);
        mailAdvanceUsedToday = true;
        DeliverReadyMail();
        RefreshMailSelector();
        // 正式使用来自背包；重新进入邮件时显示新到文章，不再次扣券。
        return true;
    }
    private void SelectArticle(Row row)
    {
        if (row.data == null || !interactionGate.CanAct) return;
        selectedPageKey = row.data.pageKey;
        row.data.isRead = true;
        if (active.statusText) active.statusText.text = "已选择：" + row.data.title;
        RefreshRows();
    }
    private bool CanIdentify(InformationPage item)
    {
        return ready && isActiveAndEnabled && interactionGate.CanAct && !dayEnded &&
            !rumorUsedToday && item != null && item.isRead && item.hasTruthSource &&
            !item.hasJudgment && ReferenceEquals(FindPage(item.pageKey), item);
    }
    public bool CanIdentifySelectedRumor() => CanIdentify(FindPage(selectedPageKey));
    public bool TryIdentifySelectedRumor(out bool judgedTrue)
        => TryIdentifyRumor(FindPage(selectedPageKey), out judgedTrue);

    // 行情判定口径需确认。没有配置就拒绝出售报告，不给假结果。
    public bool CanShowMarketReport() => isActiveAndEnabled && ready && interactionGate.CanAct && !dayEnded &&
        day >= 2 && !reportUsedToday && market && market.ReportRuleConfigured;
    public bool TryShowMarketReport(out string text)
    {
        text = "";
        if (!CanShowMarketReport()) return false;
        text = market.GetMarketReport();
        reportUsedToday = true;
        return true; // B 在自己的购买结果区展示 text。
    }
    public void CloseForRestore() { CloseWindow(); }
}
