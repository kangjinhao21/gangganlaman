using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Serialization;
using UnityEngine.UI;

/// <summary>背景内嵌关闭图案的独立悬停圆环，不修改透明点击区域或背景。</summary>
[DisallowMultipleComponent]
[ExecuteAlways]
[RequireComponent(typeof(Button))]
public sealed class CloseButtonHoverRing : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [Header("圆环外观")]
    [SerializeField] private Vector2 positionOffset;
    [FormerlySerializedAs("diameter")]
    [SerializeField, Min(1f)] private float width = 76f;
    [SerializeField, Min(1f)] private float height = 76f;
    [SerializeField, Min(0.1f)] private float thickness = 3f;
    [SerializeField] private Color color = new Color(1f, 0.78f, 0.2f, 1f);
    [Tooltip("最终透明度为颜色 Alpha 乘以此值。")]
    [SerializeField, Range(0f, 1f)] private float opacity = 1f;
    [Header("编辑模式")]
    [Tooltip("仅在编辑模式显示圆环；需先在层级中启用事件详情窗口。Play 模式仍由鼠标悬停控制。")]
    [SerializeField] private bool previewInEditMode;

    private Button button;
    private Image ring;
    private Sprite ringSprite;
    private Texture2D ringTexture;
    private bool needsRefresh = true;
    private bool hovered;

    private bool Interactive => button != null && button.IsInteractable()
        && !UIEffectProfile.IsExcluded(this)
        && (GetComponent<UIEffectProfile>() == null || GetComponent<UIEffectProfile>().shape == UIEffectProfile.Shape.Circle);

    private void OnEnable()
    {
        button = GetComponent<Button>();
        hovered = false;
        needsRefresh = true;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.update += RefreshEditorPreview;
#endif
    }

    // OnValidate 可能在加载期间调用，只标记刷新，避免在其中创建或销毁 Unity 对象。
    private void OnValidate()
    {
        width = Mathf.Max(1f, width);
        height = Mathf.Max(1f, height);
        thickness = Mathf.Max(0.1f, thickness);
        opacity = Mathf.Clamp01(opacity);
        needsRefresh = true;
    }

#if UNITY_EDITOR
    private void RefreshEditorPreview()
    {
        if (!Application.IsPlaying(gameObject) && this != null && isActiveAndEnabled)
            Update();
    }
#endif

    private void Update()
    {
        bool playing = Application.IsPlaying(gameObject);
        if (!playing && !previewInEditMode)
        {
            if (ring != null) ReleaseRing();
            return;
        }
        if (needsRefresh || ring == null)
        {
            ReleaseRing();
            CreateRing();
            needsRefresh = false;
        }
        ring.enabled = playing ? hovered && Interactive : previewInEditMode;
    }

    private void CreateRing()
    {
        // 透明圆心和外侧：描边仅来自圆环像素，不使用矩形 Outline。
        const int size = 128;
        ringTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "CloseButtonHoverRing",
            hideFlags = HideFlags.HideAndDontSave,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        var pixels = new Color[size * size];
        float outer = size * 0.5f - 1f;
        float inner = Mathf.Max(0f, outer - thickness * size / Mathf.Min(width, height));
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float radius = new Vector2(x + 0.5f - size * 0.5f, y + 0.5f - size * 0.5f).magnitude;
            float alpha = Mathf.Clamp01(outer - radius) * Mathf.Clamp01(radius - inner);
            pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
        }
        ringTexture.SetPixels(pixels);
        ringTexture.Apply(false, true);
        ringSprite = Sprite.Create(ringTexture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        ringSprite.hideFlags = HideFlags.HideAndDontSave;

        var go = new GameObject("HoverRing", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        // 预览和运行时生成物都不写入场景；仅保存本组件的可调参数。
        go.hideFlags = HideFlags.HideAndDontSave;
        go.layer = gameObject.layer;
        go.transform.SetParent(transform, false);
        ring = go.GetComponent<Image>();
        ring.sprite = ringSprite;
        ring.color = new Color(color.r, color.g, color.b, color.a * opacity);
        ring.raycastTarget = false;
        ring.rectTransform.anchorMin = ring.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        ring.rectTransform.anchoredPosition = positionOffset;
        ring.rectTransform.sizeDelta = new Vector2(width, height);
        ring.enabled = false;
    }

    private void OnDisable()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.update -= RefreshEditorPreview;
#endif
        hovered = false;
        ReleaseRing();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovered = Interactive;
        if (ring != null) ring.enabled = hovered;
    }

    public void OnPointerExit(PointerEventData eventData) => HideRing();

    private void HideRing()
    {
        hovered = false;
        if (ring != null) ring.enabled = false;
    }

    private void OnDestroy() => ReleaseRing();

    private void ReleaseRing()
    {
        if (ring != null)
        {
            ring.enabled = false;
            Release(ring.gameObject);
        }
        Release(ringSprite);
        Release(ringTexture);
        ring = null;
        ringSprite = null;
        ringTexture = null;
    }

    private static void Release(Object value)
    {
        if (value == null) return;
        if (Application.isPlaying) Destroy(value);
        else DestroyImmediate(value);
    }
}
