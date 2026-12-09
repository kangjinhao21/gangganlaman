using UnityEngine.UI;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

// 负责抽取事件、推进节点，并计算下一次翻牌的涨跌。
public partial class MarketEventController : MonoBehaviour
{
    [SerializeField] private TimeController clock;
    [SerializeField] private InformationWindowController readers;
    [SerializeField] private TMP_Text bulletin;
    // 整个事件面板的点击组件。
    [SerializeField] private Button eventPanelButton;

    // 当前事件的页码文字。
    [SerializeField] private TMP_Text eventPageText;
    // 早晨从晨间池抽取，成功翻牌后才有机会从插入池抽取。
    [SerializeField] private MarketEventDefinition[] morningPool, insertPool;
    [Min(0)] public int morningCount = 1, maxInserts = 1;
    [Min(1)] public int maxActive = 2, maxNewPerDay = 2;
    [Range(0, 100)] public float insertChance = 15, baseUpChance = 50;
    public Vector2 upRange = new Vector2(10, 16);
    public Vector2 downRange = new Vector2(8, 14);

    // 记录进行中的事件、当前节点及剩余格数。
    private class Live
    {
        public MarketEventDefinition data;
        public MarketEventDefinition.Node node;
        public int left;
        public int runId;
    }
    private readonly List<Live> live = new List<Live>();

    // 记录当前轮次已经触发的事件。
    // 7天模式只有一轮，长周期模式允许循环。
    private readonly HashSet<string> triggeredEvents =
        new HashSet<string>();

    // 保存玩家当前查看的活动事件。
    private Live selectedEvent;
    private int day = 1, created, inserted;
    private bool bound;
    [SerializeField] private EventPresentationCatalog presentationCatalog;
    private int runSerial;
    public event System.Action DisplayChanged;

    private void Awake()
    {
        if (!clock || !readers || !bulletin)
        {
            Debug.LogError("MarketEvent: missing reference.", this);
            enabled = false;
        }
    }
    // 监听实际扣时和换日，两者分别驱动节点和晨间抽取。
    private void OnEnable()
    {
        if (!clock || !readers || !bulletin) return;
        clock.TimeSpent += Advance;
        clock.DayStarted += NextMorning;

        bound = true;

        RefreshBulletin();
    }
    // 首日抽取晨间事件并刷新面板。
    private void Start()
    {
        DrawMorning();
        RefreshBulletin();
    }
    private void OnDisable()
    {
        if (!bound) return;

        clock.TimeSpent -= Advance;
        clock.DayStarted -= NextMorning;

        bound = false;

        if (bulletin)
            bulletin.text = "";

        if (eventPageText)
            eventPageText.text = "0/0";

        if (eventPanelButton)
            eventPanelButton.interactable = false;
    }
    // 换日时清除短事件，保留跨日长事件。
    private void NextMorning()
    {
        day++;
        readers.BeginDayFromMarket(day);

        live.RemoveAll(x => !x.data.crossesDays);

        // 重置每日独立事件抽取额度。
        created = inserted = 0;

        // 抽取晨间新事件。
        DrawMorning();

        RefreshBulletin();
    }

    // 从晨间事件池抽取指定数量的事件。
    private void DrawMorning()
    {
        for (int i = 0; i < morningCount; i++)
            if (!Draw(morningPool)) break;
    }
    // 成功翻牌后，按每日上限和插入概率判定。
    public void AfterSuccessfulFlip()
    {
        // ALL IN 模式里事件插得更勤，而且优先抽 ALL 专属事件
        bool allIn = Kurumi.Core.GameMode.IsAllIn;
        int cap = GetInsertCap(Kurumi.Core.GameMode.CurrentStyle);
        if (inserted >= cap) return;
        if (!Chance(allIn ? Mathf.Max(insertChance, 45f) : insertChance)) return;

        bool drawn = allIn && Draw(insertPool, true);
        if (!drawn) drawn = Draw(insertPool);

        if (drawn)
        {
            inserted++;

            if (allIn)
            {
                string desc = DescribeActiveEvents(true);
                string last = "";
                if (!string.IsNullOrEmpty(desc))
                {
                    string[] lines = desc.Split('\n');
                    for (int i = lines.Length - 1; i >= 0; i--)
                    {
                        if (lines[i].Trim().Length > 0) { last = lines[i].Trim(); break; }
                    }
                }
                global::SettlementToast.Notify("ALL IN 新事件 " + last + " ｜详情已刷新在「消息面板」与右侧事件栏", true);
            }
<<<<<<< Updated upstream
            Debug.Log($"[事件插入] 第{day}天 今日插入={inserted}/{maxInserts}");
=======
            Debug.Log($"[事件插入] 第{day}天 今日插入={inserted}/{cap}");
>>>>>>> Stashed changes
        }
    }

    // 统一计算事件节点的实际持续时间。
    private static int NodeDuration(
        MarketEventDefinition data,
        MarketEventDefinition.Node node,
        Kurumi.Core.GameMode.Style style)
    {
        int min = style == Kurumi.Core.GameMode.Style.AllIn
            && data.allModeOnly ? 5 : 1;

        return Mathf.Max(min, node.duration);
    }

    // 统一计算每日自然插入事件的上限。
    private int GetInsertCap(Kurumi.Core.GameMode.Style style)
    {
        return style == Kurumi.Core.GameMode.Style.AllIn
            ? Mathf.Max(maxInserts, 2)
            : maxInserts;
    }

    private static bool Chance(float pct)
    {
        return pct >= 100 || (pct > 0 && Random.value * 100 < pct);
    }
    // 从有根节点、本局未触发且当前未运行的候选事件中抽取一个。
    private bool Draw(MarketEventDefinition[] pool, bool allOnly = false, bool ignoreLimits = false)
    {
            // ALL 模式：任何普通事件都不允许留在池子里（含读档带进来的）
            if (Kurumi.Core.GameMode.IsAllIn)
            {
                int purged = 0;
                for (int i = live.Count - 1; i >= 0; i--)
                {
                    Live e = live[i];
                    if (e != null && e.data != null && !e.data.allModeOnly)
                    {
                        live.RemoveAt(i);
                        purged++;
                    }
                }
                if (purged > 0) Debug.Log("[MarketEvent] ALL 模式清掉普通事件 " + purged + " 个");
            }

        if (pool == null) return false;
        if (!ignoreLimits && (live.Count >= maxActive || created >= maxNewPerDay)) return false;

        var options = new List<MarketEventDefinition>();

        foreach (var data in pool)
        {
            if (!data || data.nodes == null || options.Contains(data)) continue;

            // ALL IN 专属事件只在 ALL IN 模式里抽
            if (data.allModeOnly && !Kurumi.Core.GameMode.IsAllIn) continue;

            // 只抽 ALL IN 专属池时，跳过普通事件
<<<<<<< Updated upstream
            if ((allOnly || Kurumi.Core.GameMode.IsAllIn) && !data.allModeOnly) continue;
=======
            if (allOnly && !data.allModeOnly) continue;
>>>>>>> Stashed changes

            // 夜间专属事件（瓦尔普吉斯之夜）白天不抽
            if (data.nightOnly && !DayNightTheme.IsNight) continue;

            // 排除当前正在运行的事件
            if (live.Exists(x => x.data.eventId == data.eventId))
                continue;

            // 排除本局已经触发过的事件
            if (!ignoreLimits && triggeredEvents.Contains(data.eventId)) continue;

            if (System.Array.Exists(data.nodes, n => n != null && n.parentId == 0))
                options.Add(data);
        }

        // 长周期模式下，当前事件池耗尽后允许循环抽取。
        if (options.Count == 0 &&
            Kurumi.Core.GameMode.Selected != 7)
        {
            foreach (var data in pool)
            {
                if (!data || data.nodes == null || options.Contains(data))
                    continue;

<<<<<<< Updated upstream
=======
                // 循环抽取同样遵守玩法模式与昼夜限制。
                if (data.allModeOnly && !Kurumi.Core.GameMode.IsAllIn)
                    continue;

                if (allOnly && !data.allModeOnly)
                    continue;

                if (data.nightOnly && !DayNightTheme.IsNight)
                    continue;

>>>>>>> Stashed changes
                // 不允许重复抽取仍在运行的事件。
                if (live.Exists(x => x.data.eventId == data.eventId))
                    continue;

                // 确保事件具有合法的根节点。
                if (System.Array.Exists(data.nodes,
                        n => n != null && n.parentId == 0))
                    options.Add(data);
            }

            // 仅重置当前事件池中可以重新抽取的事件标记。
            foreach (var data in options)
                triggeredEvents.Remove(data.eventId);
        }

        if (options.Count == 0) return false;

        MarketEventDefinition chosen;
        if (Kurumi.Core.GameMode.IsAllIn)
        {
            // ALL 模式下 ALL 独有事件权重 x3，普通事件权重 x1
            var weighted = new List<MarketEventDefinition>();
            foreach (var o in options)
            {
                int w = o.allModeOnly ? 3 : 1;
                for (int i = 0; i < w; i++) weighted.Add(o);
            }
            chosen = weighted[Random.Range(0, weighted.Count)];
        }
        else
        {
            chosen = options[Random.Range(0, options.Count)];
        }

        var run = new Live { data = chosen, runId = ++runSerial };

        live.Add(run);

        // 记录本次触发的事件
        triggeredEvents.Add(chosen.eventId);

        created++;

        Debug.Log(
    $"[事件抽取] 第{day}天 " +
    $"来源={(pool == morningPool ? "晨间" : "插入")} " +
    $"事件={chosen.eventId} " +
    $"今日新增={created}/{maxNewPerDay}"
);

        Enter(run, PickChild(chosen, 0));
        RefreshBulletin();

        return true;
    }
    // 只在同一父节点的直接子节点中随机选一个。
    private MarketEventDefinition.Node PickChild(MarketEventDefinition data,
                                                 int parentId)
    {
        var choices = System.Array.FindAll(data.nodes,
            n => n != null && n.parentId == parentId);
        if (choices.Length == 0) return null;
        return choices[Random.Range(0, choices.Length)];
    }
    // 进入新节点时，重设剩余格数并发布消息。
    private void Enter(Live run, MarketEventDefinition.Node node)
    {
        run.node = node;
        run.left = NodeDuration(
            run.data, node, Kurumi.Core.GameMode.CurrentStyle);

        if (Kurumi.Core.GameMode.IsAllIn && node.allEffect != Kurumi.Core.AllEffect.None)
            Kurumi.Core.AllModeEffects.Apply(node.allEffect, node.allParam, node.headline);

        // 为实际触发的事件节点生成唯一消息标识，避免重复发布。
        string id = run.data.eventId + "/run/" + run.runId + "/node/" + node.id;
        // 宝宝模式：直接在每条消息末尾补上「真假 + 影响多少概率」，普通模式保持原样。
        var texts = new[] { node.news, node.chat, node.mail, node.dm };

        if (Kurumi.Core.GameMode.ShowsTrueOdds)
        {
<<<<<<< Updated upstream
            string note = "\n\n【事件影响】" +
                (run.data.isTrueEvent ? "这是真消息。" : "这是假消息，别当真。") +
                "它本次让上涨概率 " + (node.upChancePoints >= 0 ? "+" : "") +
                node.upChancePoints.ToString("0") + " 点，" +
                "叠加后当前整体上涨概率约 " + EffectiveUpChance.ToString("0") + "%，幅度不变。";
=======
            string note = BuildEventImpactNote(run, true);
>>>>>>> Stashed changes

            for (int i = 0; i < texts.Length; i++)
            {
                // 跳过没有实际正文的信息渠道。
                if (string.IsNullOrWhiteSpace(texts[i]) ||
                    texts[i].Trim() == "0" ||
                    texts[i].Trim() == "—")
                    continue;

                // 仅为有效消息添加事件影响说明。
                texts[i] += note;
            }
        }

        readers.Publish(day, id, GetPublicTitle(run.data, node),
    texts,
    run.data.isTrueEvent,
    presentationCatalog ? presentationCatalog.Find(run.data.eventId, node.id) : null);
    }

    // 获取玩家可见的公开标题，避免泄露内部事件结论。
    private string GetPublicTitle(
        MarketEventDefinition data,
        MarketEventDefinition.Node node)
    {
        var extra = presentationCatalog
            ? presentationCatalog.Find(data.eventId, node.id)
            : null;

<<<<<<< Updated upstream
        return !string.IsNullOrWhiteSpace(extra?.publicTitle)
            ? extra.publicTitle
            : "事件动态";
=======
        if (!string.IsNullOrWhiteSpace(extra?.publicTitle))
            return extra.publicTitle;

        // 专属事件的名称本身是公开信息；普通事件仍不泄露内部标题。
        if (data.allModeOnly && !string.IsNullOrWhiteSpace(node.headline))
            return node.headline;

        return "事件动态";
>>>>>>> Stashed changes
    }

    // 根据当前活动事件刷新面板。
    private void RefreshBulletin()
    {
        if (!live.Contains(selectedEvent))
            selectedEvent = live.Count > 0 ? live[0] : null;
        var node = selectedEvent?.node;
        var extra = node == null || !presentationCatalog ? null :
            presentationCatalog.Find(selectedEvent.data.eventId, node.id);
        // 外层只显示概括，不再塞入全部正文。
        if (bulletin) bulletin.text = node == null ? "暂无事件" :
    string.IsNullOrWhiteSpace(extra?.shortSummary)
        ? GetPublicTitle(selectedEvent.data, node)
        : GetPublicTitle(selectedEvent.data, node)
            + "\n" + extra.shortSummary;
        if (eventPageText) eventPageText.text = live.Count == 0 ? "" :
            $"{live.Count} 个活动事件\n点击查看详情";
        if (eventPanelButton) eventPanelButton.interactable = live.Count > 0;
        DisplayChanged?.Invoke();
    }
    public int EventCount => live.Count;
    public int SelectedIndex => live.IndexOf(selectedEvent);
    // 只供详情页的上一页/下一页使用，不触发任何玩法动作。
    public void MoveSelected(int direction)
    {
        if (!isActiveAndEnabled || live.Count < 2) return;
        int index = Mathf.Max(0, SelectedIndex);
        selectedEvent = live[(index + direction + live.Count) % live.Count];
        RefreshBulletin();
    }
    public void NextEvent() { MoveSelected(1); } // 保留旧 API，但移除外层按钮绑定。
    public bool TryGetDetail(out string title, out string body, out Sprite picture)
    {
        title = body = ""; picture = null;
        if (selectedEvent?.node == null) return false;
        var node = selectedEvent.node;
        var extra = presentationCatalog ?
            presentationCatalog.Find(selectedEvent.data.eventId, node.id) : null;
        title = GetPublicTitle(selectedEvent.data, node);
        body = !string.IsNullOrWhiteSpace(extra?.detailBody) ? extra.detailBody : node.bulletinBody;
        picture = extra?.image != null ? extra.image : node.image;
        if (Kurumi.Core.GameMode.ShowsTrueOdds) body += BabySuffixForSelected();
        return true;
    }
    // 根据实际消耗的行动格数推进事件。
    /// <summary>「神秘抽卡」用：立刻插入一个随机事件。</summary>
    public bool TryInsertRandomEvent()
    {
<<<<<<< Updated upstream
        if (Draw(insertPool, true, true)) return true;
        return Draw(morningPool, false, true);
=======
        // 道具抽取也遵守每日新增与同时活动事件上限。
        if (Kurumi.Core.GameMode.IsAllIn && Draw(insertPool, true))
            return true;

        if (Draw(insertPool))
            return true;

        return Draw(morningPool);
>>>>>>> Stashed changes
    }

    /// <summary>「无懈可击」用：清空当前所有进行中的事件。</summary>
    public void ClearAllActive()
    {
        live.Clear();
        selectedEvent = null;
        RefreshBulletin();
    }

    private void Advance(int cost)
    {
        for (int tick = 0; tick < cost; tick++)
        {
            // 推进等待中的邮件。
            readers.AdvanceWaitingMail(1);

            for (int i = live.Count - 1; i >= 0; i--)
            {
                Live run = live[i];

                // 扣除当前节点的剩余行动格数。
                if (run.left > 0)
                    run.left--;

                // 当前节点尚未结束。
                if (run.left > 0)
                    continue;

                // 抽取当前节点的后续节点。
                var next = PickChild(run.data, run.node.id);

                // 没有后续节点，结束整个事件。
                if (next == null)
                {
                    live.RemoveAt(i);
                    continue;
                }

                // 子节点属于已有事件，不占每日新增事件额度。
                Enter(run, next);

                Debug.Log(
                    $"[子事件触发] 第{day}天 " +
                    $"事件={run.data.eventId} " +
                    $"节点={next.id} " +
                    $"剩余持续时间={run.left}"
                );
            }
        }

        RefreshBulletin();
    }


    // 只叠加真实事件的修正，然后抽取涨跌方向和幅度。
    public float RollPercent()
    {
        float chance = baseUpChance, up = 0f, down = 0f;
        foreach (var run in live)
        {
            // 等待后续节点期间，旧节点不再影响市场。
            if (run.left <= 0) continue;
            if (!run.data.isTrueEvent) continue;
            chance += run.node.upChancePoints;
            up += run.node.upMagnitudePoints;
            down += run.node.downMagnitudePoints;
        }
        bool rising = Chance(Mathf.Clamp(chance, 20, 80));
        Vector2 range = rising ? upRange : downRange;
        float shift = rising ? up : down;
        float magnitude = Random.Range(Mathf.Min(range.x, range.y),
                                      Mathf.Max(range.x, range.y));
        magnitude = Mathf.Max(0f, magnitude + shift);
        return rising ? magnitude : -magnitude;
    }
}