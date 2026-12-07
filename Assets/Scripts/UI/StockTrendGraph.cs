using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 极简走势图：记录最近 N 个价格点，用同色线段连起来，末端画一个箭头。
/// 只画线、不画轴，所有尺寸跟随 RectTransform，放在哪个面板里都行。
/// </summary>
public class StockTrendGraph : MaskableGraphic
{
    [Header("采样")]
    [SerializeField] private int maxPoints = 24;
    [SerializeField] private bool autoSample = true;
    [SerializeField] private float sampleInterval = 1f;

    [Header("外观")]
    [SerializeField] private float lineWidth = 3f;
    [SerializeField] private float padding = 6f;
    [SerializeField] private Color upColor = new Color(0.78f, 0.32f, 0.32f, 1f);
    [SerializeField] private Color downColor = new Color(0.30f, 0.62f, 0.42f, 1f);
    [SerializeField] private float arrowSize = 12f;

    private readonly List<float> values = new List<float>();
    private float timer;

    /// <summary>外部可以直接喂数据（例如股票结算时）。</summary>
    public void Push(float value)
    {
        values.Add(value);
        while (values.Count > Mathf.Max(2, maxPoints)) values.RemoveAt(0);
        SetVerticesDirty();
    }

    public void Clear()
    {
        values.Clear();
        SetVerticesDirty();
    }

    private void Update()
    {
        if (!autoSample) return;
        timer += Time.deltaTime;
        if (timer < sampleInterval) return;
        timer = 0f;

        var stocks = StockController.Instance;
        if (stocks == null) return;

        // 每过一个间隔就采一个点，值没变也会采，这样一开始就是一条平线而不是空白
        Push((float)stocks.Money);
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (values.Count < 2) return;

        Rect r = rectTransform.rect;
        float w = r.width - padding * 2f;
        float h = r.height - padding * 2f;
        if (w <= 0f || h <= 0f) return;

        float min = values[0], max = values[0];
        for (int i = 1; i < values.Count; i++)
        {
            if (values[i] < min) min = values[i];
            if (values[i] > max) max = values[i];
        }
        if (Mathf.Approximately(min, max)) { min -= 1f; max += 1f; }

        bool up = values[values.Count - 1] >= values[0];
        Color color = up ? upColor : downColor;
        color.a *= color.a >= 1f ? 1f : 1f;
        color.a = this.color.a;

        Vector2 At(int i)
        {
            float t = i / (float)(values.Count - 1);
            float v = Mathf.InverseLerp(min, max, values[i]);
            return new Vector2(r.xMin + padding + t * w, r.yMin + padding + v * h);
        }

        int start = vh.currentVertCount;
        for (int i = 0; i < values.Count - 1; i++)
        {
            Vector2 a = At(i), b = At(i + 1);
            Vector2 dir = (b - a).normalized;
            Vector2 n = new Vector2(-dir.y, dir.x) * (lineWidth * 0.5f);
            AddQuad(vh, a - n, a + n, b + n, b - n, color);
        }

        // 末端箭头：用三角形标出方向
        Vector2 last = At(values.Count - 1);
        Vector2 prev = At(values.Count - 2);
        Vector2 d = (last - prev).normalized;
        Vector2 p = new Vector2(-d.y, d.x) * (arrowSize * 0.5f);
        AddTri(vh, last + d * arrowSize, last - p, last + p, color);

        _ = start;
    }

    private static void AddQuad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color)
    {
        int i = vh.currentVertCount;
        vh.AddVert(a, color, Vector2.zero);
        vh.AddVert(b, color, Vector2.zero);
        vh.AddVert(c, color, Vector2.zero);
        vh.AddVert(d, color, Vector2.zero);
        vh.AddTriangle(i, i + 1, i + 2);
        vh.AddTriangle(i + 2, i + 3, i);
    }

    private static void AddTri(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Color color)
    {
        int i = vh.currentVertCount;
        vh.AddVert(a, color, Vector2.zero);
        vh.AddVert(b, color, Vector2.zero);
        vh.AddVert(c, color, Vector2.zero);
        vh.AddTriangle(i, i + 1, i + 2);
    }
}
