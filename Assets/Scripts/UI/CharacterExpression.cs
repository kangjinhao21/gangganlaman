using System.Collections;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// 右下角久留美的颜艺贴图：
/// 鼠标放到卡牌上 → 换成"期待开奖"，离开 → 回到默认；
/// 每次换图都让立绘"跳一下"。
/// 不生成任何 UI，图片和判定区域都在 Inspector 里拖。
/// </summary>
[DisallowMultipleComponent]
public class CharacterExpression : MonoBehaviour
{
    [Header("立绘")]
    [SerializeField] private Image portrait;
    [Tooltip("平时显示的贴图")]
    [SerializeField] private Sprite idleSprite;
    [Tooltip("鼠标压在卡牌上时显示的贴图")]
    [SerializeField] private Sprite hoverSprite;

    [Header("悬停判定区域")]
    [Tooltip("拖卡牌容器 CardGrid；鼠标落在它的矩形里就算“看着牌”")]
    [SerializeField] private RectTransform hoverArea;
    [Tooltip("Screen Space - Overlay 留空即可")]
    [SerializeField] private Camera uiCamera;

    [Header("切换时跳一下")]
    [SerializeField] private float jumpScale = 1.06f;
    [SerializeField] private float upTime = 0.07f;
    [SerializeField] private float downTime = 0.16f;
    [SerializeField] private float landScale = 0.98f;

    private Coroutine jumpRoutine;
    private Vector3 baseScale = Vector3.one;

    private void Awake()
    {
        if (portrait == null) portrait = GetComponent<Image>();
        if (portrait != null)
        {
            baseScale = portrait.rectTransform.localScale;
            if (idleSprite != null) portrait.sprite = idleSprite;
        }
    }

    private void Update()
    {
        if (portrait == null) return;
        if (GameResultPanel.AnyShown) return;

        var desired = IsPointerOverCards() ? hoverSprite : idleSprite;
        if (desired == null || portrait.sprite == desired) return;

        portrait.sprite = desired;
        PlayJump();
    }

    private bool IsPointerOverCards()
    {
        if (hoverArea == null) return false;

        Vector2 pointer;
#if ENABLE_INPUT_SYSTEM
        var device = Pointer.current;
        if (device == null) return false;
        pointer = device.position.ReadValue();
#else
        pointer = Input.mousePosition;
#endif

        Camera cam = uiCamera;
        if (cam == null)
        {
            var canvas = hoverArea.GetComponentInParent<Canvas>();
            if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay) cam = canvas.worldCamera;
        }

        return RectTransformUtility.RectangleContainsScreenPoint(hoverArea, pointer, cam);
    }

    private void PlayJump()
    {
        if (portrait == null) return;
        if (jumpRoutine != null) StopCoroutine(jumpRoutine);
        jumpRoutine = StartCoroutine(JumpRoutine());
    }

    private IEnumerator JumpRoutine()
    {
        Transform t = portrait.rectTransform;

        // 起跳
        float time = 0f;
        while (time < upTime)
        {
            time += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(time / upTime);
            t.localScale = Vector3.Lerp(baseScale, baseScale * jumpScale, EaseOut(k));
            yield return null;
        }

        // 落地压一下
        time = 0f;
        while (time < downTime)
        {
            time += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(time / downTime);
            float s = Mathf.Lerp(jumpScale, landScale, EaseOut(k));
            t.localScale = baseScale * s;
            yield return null;
        }

        // 回正
        time = 0f;
        const float settle = 0.1f;
        while (time < settle)
        {
            time += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(time / settle);
            t.localScale = baseScale * Mathf.Lerp(landScale, 1f, EaseOut(k));
            yield return null;
        }

        t.localScale = baseScale;
        jumpRoutine = null;
    }

    private static float EaseOut(float k) => 1f - (1f - k) * (1f - k);
}
