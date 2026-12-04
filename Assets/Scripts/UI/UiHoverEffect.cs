using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 通用按钮手感：鼠标移上去放大一点，移开缩回去；点一下让右下角立绘弹一下。
/// 卡牌、菜单按钮都能用，不生成任何 UI。
/// </summary>
[DisallowMultipleComponent]
public class UiHoverEffect : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
{
    [Tooltip("悬停时放大到多少倍")]
    [SerializeField] private float hoverScale = 1.06f;

    [Tooltip("按下时再缩到多少倍")]
    [SerializeField] private float pressScale = 0.98f;

    [Tooltip("过渡时间（秒）")]
    [SerializeField] private float duration = 0.09f;

    [Tooltip("点击时是否让立绘弹一下")]
    [SerializeField] private bool bouncePortrait = true;

    private RectTransform rect;
    private Vector3 baseScale = Vector3.one;
    private Coroutine scaleRoutine;
    private bool hovering;
    private bool pressed;

    private void Awake()
    {
        rect = transform as RectTransform;
        baseScale = transform.localScale;
    }

    private void OnDisable()
    {
        if (scaleRoutine != null)
        {
            StopCoroutine(scaleRoutine);
            scaleRoutine = null;
        }
        if (rect != null) transform.localScale = baseScale;
        hovering = false;
        pressed = false;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovering = true;
        AnimateTo(hovering && !pressed ? hoverScale : pressScale);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovering = false;
        pressed = false;
        AnimateTo(1f);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        pressed = true;
        AnimateTo(pressScale);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        pressed = false;
        AnimateTo(hovering ? hoverScale : 1f);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!bouncePortrait) return;
        CharacterExpression.BounceAll();
    }

    private void AnimateTo(float multiplier)
    {
        if (rect == null) return;
        if (!isActiveAndEnabled)
        {
            transform.localScale = baseScale * multiplier;
            return;
        }

        if (scaleRoutine != null) StopCoroutine(scaleRoutine);
        scaleRoutine = StartCoroutine(ScaleRoutine(baseScale * multiplier));
    }

    private IEnumerator ScaleRoutine(Vector3 target)
    {
        Vector3 from = transform.localScale;
        float time = 0f;
        float len = Mathf.Max(0.01f, duration);
        while (time < len)
        {
            time += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(time / len);
            transform.localScale = Vector3.Lerp(from, target, k);
            yield return null;
        }

        transform.localScale = target;
        scaleRoutine = null;
    }
}
