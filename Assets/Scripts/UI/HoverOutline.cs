using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 鼠标移到控件上时给它的贴图加一圈描边（用 uGUI 自带的 Outline 效果，
/// 参数和日常调 Outline 组件完全一样），移开就关掉。
/// 不需要改任何图片资源，也不生成 UI。
/// </summary>
[DisallowMultipleComponent]
public class HoverOutline : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler, IPointerClickHandler
{
    [Tooltip("描哪张图；留空则用自身的 GetComponent<Graphic>()")]
    [SerializeField] private Graphic target;

    [Tooltip("描边颜色")]
    [SerializeField] private Color color = new Color(1f, 0.78f, 0.2f, 1f);

    [Tooltip("描边偏移，越大越粗")]
    [SerializeField] private Vector2 distance = new Vector2(4f, -4f);

    [Tooltip("勾上后键盘选中（Select）也描边")]
    [SerializeField] private bool outlineWhenSelected = true;

    [Tooltip("点击时是否让右下角立绘弹一下")]
    [SerializeField] private bool bouncePortraitOnClick = true;

    private Outline outline;
    private bool selected;

    private void Awake()
    {
        EnsureOutline();
    }

    private void OnDisable()
    {
        selected = false;
        SetOutline(false);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        SetOutline(true);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        SetOutline(selected);
    }

    public void OnSelect(BaseEventData eventData)
    {
        if (!outlineWhenSelected) return;
        selected = true;
        SetOutline(true);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!bouncePortraitOnClick || !UIEffectProfile.CanOutline(this, target)) return;
        CharacterExpression.BounceAll();
    }

    public void OnDeselect(BaseEventData eventData)
    {
        selected = false;
        SetOutline(false);
    }

    private void EnsureOutline()
    {
        if (UIEffectProfile.IsExcluded(this)) return;
        if (outline != null) return;

        var graphic = target;
        if (graphic == null && TryGetComponent<Button>(out var button)) graphic = button.targetGraphic;
        if (graphic == null) graphic = GetComponent<Graphic>();
        if (graphic == null) return;
        target = graphic;
        if (!UIEffectProfile.CanOutline(this, graphic)) return;
        // Own only this effect; never reconfigure an authored decorative Outline.
        outline = graphic.gameObject.AddComponent<Outline>();

        outline.effectColor = color;
        outline.effectDistance = distance;
        outline.useGraphicAlpha = true;
        outline.enabled = false;
    }

    private void SetOutline(bool on)
    {
        if (on && (!UIEffectProfile.CanOutline(this, target) ||
            (TryGetComponent<Selectable>(out var selectable) && !selectable.IsInteractable()))) on = false;
        if (outline == null && on) EnsureOutline();
        if (outline == null) return;

        outline.effectColor = color;
        outline.effectDistance = distance;
        outline.enabled = on;
    }

    private void OnDestroy()
    {
        if (outline != null) { outline.enabled = false; Destroy(outline); }
    }

    private void LateUpdate()
    {
        if (outline != null && outline.enabled && (!UIEffectProfile.CanOutline(this, target) ||
            (TryGetComponent<Selectable>(out var selectable) && !selectable.IsInteractable()))) SetOutline(false);
    }

    /// <summary>给某个控件挂上描边，已经挂过就跳过（显式配置入口）。</summary>
    public static void Attach(GameObject go)
    {
        if (go == null) return;
        if (UIEffectProfile.IsExcluded(go.transform)) return;
        if (go.GetComponent<HoverOutline>() != null) return;
        go.AddComponent<HoverOutline>();
    }

    /// <summary>指定要描边的图（运行时调用，不影响 Inspector 里拖的值）。</summary>
    public void SetTarget(Graphic graphic)
    {
        if (graphic == null) return;
        if (target == graphic && outline != null) return;
        if (outline != null) { outline.enabled = false; Destroy(outline); }
        target = graphic;
        outline = null;
        EnsureOutline();
    }
}
