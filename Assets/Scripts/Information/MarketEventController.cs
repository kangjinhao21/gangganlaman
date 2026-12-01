using UnityEngine.UI;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

// 负责抽取事件、推进节点，并计算下一次翻牌的涨跌。
public class MarketEventController : MonoBehaviour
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
    public Vector2 upRange = new Vector2(8, 14);
    public Vector2 downRange = new Vector2(8, 14);

    // 记录进行中的事件、当前节点及剩余格数。
    private class Live
    {
        public MarketEventDefinition data;
        public MarketEventDefinition.Node node;
        public int left;
    }
    private readonly List<Live> live = new List<Live>();
    // 保存玩家当前查看的活动事件。
    private Live selectedEvent;
    private int day = 1, created, inserted;
    private bool bound;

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

        live.RemoveAll(x => !x.data.crossesDays);

        created = inserted = 0;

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
        if (inserted >= maxInserts || !Chance(insertChance)) return;
        if (Draw(insertPool)) inserted++;
    }
    private static bool Chance(float pct)
    {
        return pct >= 100 || (pct > 0 && Random.value * 100 < pct);
    }
    // 从有根节点且当前未运行的候选事件中抽取一个。
    private bool Draw(MarketEventDefinition[] pool)
    {
        if (pool == null || live.Count >= maxActive ||
            created >= maxNewPerDay) return false;
        var options = new List<MarketEventDefinition>();
        foreach (var data in pool)
        {
            if (!data || data.nodes == null || options.Contains(data)) continue;
            if (live.Exists(x => x.data == data)) continue;
            if (System.Array.Exists(data.nodes, n => n != null && n.parentId == 0))
                options.Add(data);
        }
        if (options.Count == 0) return false;
        var chosen = options[Random.Range(0, options.Count)];
        var run = new Live { data = chosen };
        live.Add(run);
        created++;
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
        run.left = Mathf.Max(1, node.duration);

        string id = run.data.eventId + "/" + node.id;

        // 发布消息时同时保存来源事件真假。
        readers.Publish(day, id, node.headline,
            new[] { node.news, node.chat, node.mail, node.dm },
            run.data.isTrueEvent);

        Debug.Log($"Event {id} day={day} slots={run.left}");
    }
    // 根据当前活动事件刷新面板。
    private void RefreshBulletin()
    {
        int count = live.Count;

        // 当前查看的事件已经结束时，自动选择其他事件。
        if (!live.Contains(selectedEvent))
            selectedEvent = count > 0 ? live[0] : null;

        int index = live.IndexOf(selectedEvent);

        // 显示当前事件节点的标题及正文。
        if (bulletin)
        {
            var node = selectedEvent?.node;

            bulletin.text = node == null ? "暂无事件" :
                (string.IsNullOrWhiteSpace(node.bulletinBody)
                    ? node.headline
                    : node.headline + "\n" + node.bulletinBody);
        }

        // 更新事件页码。
        if (eventPageText)
            eventPageText.text = $"{index + 1}/{count}";

        // 只有多个事件同时存在时才允许切换。
        if (eventPanelButton)
            eventPanelButton.interactable = count > 1;
    }

    // 点击整个事件面板，切换至下一事件。
    public void NextEvent()
    {
        if (!isActiveAndEnabled || live.Count < 2) return;

        int index = live.IndexOf(selectedEvent);

        selectedEvent = live[(index + 1) % live.Count];

        RefreshBulletin();
    }
    // 根据实际消耗的行动格数推进事件。
    private void Advance(int cost)
    {
        for (int tick = 0; tick < cost; tick++)
        {
            for (int i = live.Count - 1; i >= 0; i--)
            {
                Live run = live[i];

                if (--run.left > 0) continue;

                var next = PickChild(run.data, run.node.id);

                if (next == null)
                    live.RemoveAt(i);
                else
                    Enter(run, next);
            }
        }

        // 所有事件推进完成后，统一刷新面板。
        RefreshBulletin();
    }
    // 只叠加真实事件的修正，然后抽取涨跌方向和幅度。
    public float RollPercent()
    {
        float chance = baseUpChance, up = 0f, down = 0f;
        foreach (var run in live)
        {
            if (!run.data.isTrueEvent) continue;
            chance += run.node.upChancePoints;
            up += run.node.upMagnitudePoints;
            down += run.node.downMagnitudePoints;
        }
        bool rising = Chance(Mathf.Clamp(chance, 0, 100));
        Vector2 range = rising ? upRange : downRange;
        float shift = rising ? up : down;
        float magnitude = Random.Range(Mathf.Min(range.x, range.y),
                                      Mathf.Max(range.x, range.y));
        magnitude = Mathf.Max(0f, magnitude + shift);
        return rising ? magnitude : -magnitude;
    }
}