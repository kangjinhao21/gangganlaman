using System.Text;
using UnityEngine;
using Kurumi.Core;

// 只读市场数据及事件信息，供状态面板和详情窗口使用。
public partial class MarketEventController
{
    public float EffectiveUpChance =>
        Mathf.Clamp(baseUpChance + SumPoints(x => x.upChancePoints), 20f, 80f);

    public float UpChanceDelta => SumPoints(x => x.upChancePoints);
    public float UpMagnitudeShift => SumPoints(x => x.upMagnitudePoints);
    public float DownMagnitudeShift => SumPoints(x => x.downMagnitudePoints);

    public int ActiveEventCount
    {
        get
        {
            int n = 0;
            foreach (var run in live)
                if (run.left > 0) n++;
            return n;
        }
    }

    // 特殊效果与基础市场概率分开描述。
    private static bool HasSpecialEffect(Live run)
    {
        return GameMode.IsAllIn && run.node.allEffect != AllEffect.None;
    }

    private static string SignedPoints(float points)
    {
        return (points >= 0f ? "+" : "") + points.ToString("0.##");
    }

    // withSpecialBody 仅用于四渠道消息，详情页已经显示原正文。
    private string BuildEventImpactNote(Live run, bool withSpecialBody)
    {
        if (run == null || !run.data || run.node == null)
            return string.Empty;

        var node = run.node;
        bool truth = run.data.isTrueEvent;
        bool special = HasSpecialEffect(run);
        var sb = new StringBuilder("\n\n【事件影响】");
        sb.Append(truth ? "这是真消息。" : "这是假消息。");

        if (special)
        {
            sb.Append("本事件含 ALL IN 特殊规则。");
            if (withSpecialBody && !string.IsNullOrWhiteSpace(node.bulletinBody))
                sb.Append("\n").Append(node.bulletinBody);
            else
                sb.Append("具体规则见事件正文。");
        }

        float chance = truth ? node.upChancePoints : 0f;
        float up = truth ? node.upMagnitudePoints : 0f;
        float down = truth ? node.downMagnitudePoints : 0f;

        if (!special || chance != 0f || up != 0f || down != 0f)
        {
            sb.Append("\n基础市场修正：上涨概率 ")
                .Append(SignedPoints(chance)).Append(" 个百分点，上涨幅度 ")
                .Append(SignedPoints(up)).Append(" 个百分点，下跌幅度 ")
                .Append(SignedPoints(down)).Append(" 个百分点。");
        }

        sb.Append("\n当前基础市场上涨概率约 ")
            .Append(EffectiveUpChance.ToString("0.##")).Append("%。");

        if (GameMode.IsAllIn)
            sb.Append("特殊效果及道具可能改变实际涨跌结果。");

        return sb.ToString();
    }

    public string DescribeActiveEvents(bool withPoints = true)
    {
        var sb = new StringBuilder();
        foreach (var run in live)
        {
            if (run.left <= 0) continue;
            sb.Append("  「").Append(GetPublicTitle(run.data, run.node))
                .Append("」剩 ").Append(run.left).Append(" 格");

            if (withPoints)
            {
                float points = run.data.isTrueEvent ? run.node.upChancePoints : 0f;
                if (HasSpecialEffect(run))
                {
                    sb.Append("，特殊规则见详情");
                    if (points != 0f)
                        sb.Append("，基础涨概率 ").Append(SignedPoints(points));
                }
                else
                    sb.Append("，基础涨概率 ").Append(SignedPoints(points));
            }
            sb.AppendLine();
        }
        return sb.ToString();
    }

    private float SumPoints(System.Func<MarketEventDefinition.Node, float> selector)
    {
        float total = 0f;
        foreach (var run in live)
        {
            if (run.left <= 0 || !run.data.isTrueEvent) continue;
            total += selector(run.node);
        }
        return total;
    }

    // 保留旧接口；详情页与消息共用相同说明规则。
    public string BabySuffixForSelected()
    {
        return BuildEventImpactNote(selectedEvent, false);
    }
}
