using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 股票走势图：直接读 <see cref="Stock.history"/>（每天结算/调试改价时由 Stock 记一笔），
/// 再加上当前价作为最后一个点，画成折线并在末端画箭头。
/// 不自己采样、不自己存数据，数据只有 Stock 那一份。
/// </summary>
public class StockTrendGraph : MaskableGraphic
{
    [Header("数据源")]
    [Tooltip("留空则用场景里的 StockController.Instance")]
    [SerializeField] private StockController controller;

    [Tooltip("只画最近多少个点，0 表示全画（Stock.history 上限 200）")]
    [SerializeField] private int maxPoints = 24;

    [Header("外观")]
    [SerializeField] private float lineWidth = 3f;
    [SerializeField] private float padding = 6f;
    [SerializeField] private Color upColor = new Color(0.80f, 0.33f, 0.30f, 1f);
    [SerializeField] private Color downColor = new Color(0.28f, 0.60f, 0.40f, 1f);
    [SerializeField] private float arrowSize = 11f;

    private readonly List<float> points = new List<float>();
    private StockController bound;

    private StockController Controller
    {
        get
        {
            if (controller != null) return controller;
            return StockController.Instance;
        }
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        Bind();
        SetVerticesDirty();
    }

    protected override void OnDisable()
    {
        Unbind();
        base.OnDisable();
    }

    private void Update()
    {
        // 换场景 / 读档后 Instance 会变，这里做一次廉价的重新绑定
        if (Controller != bound) Bind();
    }

    private void Bind()
    {
        var target = Controller;
        if (target == bound) return;
        Unbind();
        bound = target;
        if (bound != null) bound.OnStockChanged += HandleStockChanged;
        SetVerticesDirty();
    }

    private void Unbind()
    {
        if (bound != null) bound.OnStockChanged -= HandleStockChanged;
        bound = null;
    }

    private void HandleStockChanged(Stock stock)
    {
        SetVerticesDirty();
    }

    /// <summary>外部改完价格但没走事件时，手动刷一下。</summary>
    public void Refresh()
    {
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();

        var target = Controller;
        var stock = target != null ? target.Stock : null;
        if (stock == null) return;

        points.Clear();
        var history = stock.history;
        if (history != null)
        {
            int from = 0;
            if (maxPoints > 0 && history.Count > maxPoints) from = history.Count - maxPoints;
            for (int i = from; i < history.Count; i++) points.Add((float)history[i]);
        }
        points.Add((float)stock.price);   // 当前价作为最后一个点

        if (points.Count < 2) return;

        Rect r = rectTransform.rect;
        float w = r.width - padding * 2f;
        float h = r.height - padding * 2f;
        if (w <= 0f || h <= 0f) return;

        float min = points[0], max = points[0];
        for (int i = 1; i < points.Count; i++)
        {
            if (points[i] < min) min = points[i];
            if (points[i] > max) max = points[i];
        }
        if (Mathf.Approximately(min, max))
        {
            min -= Mathf.Max(1f, Mathf.Abs(min) * 0.02f);
            max += Mathf.Max(1f, Mathf.Abs(max) * 0.02f);
        }

        bool up = points[points.Count - 1] >= points[0];
        Color color = up ? upColor : downColor;
        color.a *= this.color.a;

        Vector2 At(int i)
        {
            float t = i / (float)(points.Count - 1);
            float v = Mathf.InverseLerp(min, max, points[i]);
            return new Vector2(r.xMin + padding + t * w, r.yMin + padding + v * h);
        }

        for (int i = 0; i < points.Count - 1; i++)
        {
            Vector2 a = At(i), b = At(i + 1);
            Vector2 dir = (b - a).sqrMagnitude > 0.0001f ? (b - a).normalized : Vector2.right;
            Vector2 n = new Vector2(-dir.y, dir.x) * (lineWidth * 0.5f);
            AddQuad(vh, a - n, a + n, b + n, b - n, color);
        }

        Vector2 last = At(points.Count - 1);
        Vector2 prev = At(points.Count - 2);
        Vector2 d = (last - prev).sqrMagnitude > 0.0001f ? (last - prev).normalized : Vector2.right;
        Vector2 p = new Vector2(-d.y, d.x) * (arrowSize * 0.5f);
        AddTri(vh, last + d * arrowSize, last - p, last + p, color);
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
