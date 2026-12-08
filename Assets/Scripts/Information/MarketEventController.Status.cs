using System.Text;
using UnityEngine;

// 只读的「当前实际生效值」，供角色状态面板等 UI 展示。
// RollPercent() 的计算口径在这里复刻一份，避免两处各写一遍。
public partial class MarketEventController
{
    // 当前生效的上涨概率（已叠加进行中事件的修正，并夹在 20~80 之间）。
    public float EffectiveUpChance
    {
        get { return Mathf.Clamp(baseUpChance + SumPoints(x => x.upChancePoints), 20f, 80f); }
    }

    // 未夹取前的原始修正，用于告诉玩家「因为事件多了多少」。
    public float UpChanceDelta { get { return SumPoints(x => x.upChancePoints); } }

    public float UpMagnitudeShift { get { return SumPoints(x => x.upMagnitudePoints); } }

    public float DownMagnitudeShift { get { return SumPoints(x => x.downMagnitudePoints); } }

    // 还在跑的（剩余格数 > 0）事件数量。
    public int ActiveEventCount
    {
        get
        {
            int n = 0;
            for (int i = 0; i < live.Count; i++)
                if (live[i].left > 0) n++;
            return n;
        }
    }

    // 逐条列出正在生效的事件，给面板直接用。
    public string DescribeActiveEvents(bool withPoints = true)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < live.Count; i++)
        {
            var run = live[i];
            if (run.left <= 0) continue;

            sb.Append("  「" + run.node.headline + "」剩 " + run.left + " 格");

            if (withPoints)
            {
                float points = run.data.isTrueEvent ? run.node.upChancePoints : 0f;
                sb.Append("，涨概率 " + (points >= 0f ? "+" : "") + points.ToString("0"));
            }

            sb.AppendLine();
        }

        return sb.ToString();
    }

    // 累加所有仍在生效、且为真事件节点的某个字段。
    private float SumPoints(System.Func<MarketEventDefinition.Node, float> selector)
    {
        float total = 0f;
        for (int i = 0; i < live.Count; i++)
        {
            var run = live[i];
            if (run.left <= 0) continue;
            if (!run.data.isTrueEvent) continue;
            total += selector(run.node);
        }

        return total;
    }

    // 宝宝模式：给事件详情补一段人话说明（真假 + 对上涨概率的影响）。
    public string BabySuffixForSelected()
    {
        if (selectedEvent?.data == null || selectedEvent.node == null) return string.Empty;
        var node = selectedEvent.node;
        string truth = selectedEvent.data.isTrueEvent ? "这是真的。" : "这是假的。";
        float pts = node.upChancePoints;
        string effect = pts > 0f
            ? "它会把上涨概率抬高 " + pts.ToString("0") + " 个点"
            : pts < 0f
                ? "它会把上涨概率压低 " + (-pts).ToString("0") + " 个点"
                : "它不影响涨跌概率";
        return "\n\n【宝宝模式】" + truth + effect +
            "，叠加后当前整体上涨概率约 " + EffectiveUpChance.ToString("0") + "%（涨跌幅不变）。";
    }
}
