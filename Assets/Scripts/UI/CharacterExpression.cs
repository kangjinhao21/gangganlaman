using System.Collections;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// 右下角久留美的颜艺贴图：
/// 鼠标放到卡牌上 → 换成"期待开奖"，离开 → 回到默认；
/// 翻牌出结果后 → 按涨跌换成对应的表情，过一会儿再回默认；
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

    [Header("翻牌结果表情")]
    [Tooltip("涨了（小赚）")]
    [SerializeField] private Sprite gainSprite;
    [Tooltip("跌了（小亏）")]
    [SerializeField] private Sprite smallLossSprite;
    [Tooltip("大跌，慌")]
    [SerializeField] private Sprite crashSprite;
    [Tooltip("涨得多，得意")]
    [SerializeField] private Sprite smugSprite;
    [Tooltip("大涨/大跌的分界线（百分比）")]
    [SerializeField] private float bigMovePercent = 8f;
    [Tooltip("表情保持多久再回默认（秒）")]
    [SerializeField] private float reactionSeconds = 1.8f;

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
    private Coroutine reactionRoutine;
    private Sprite reactionSprite;
    private CardBoardController board;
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

    private void OnEnable()
    {
        BindBoard();
    }

    private void OnDisable()
    {
        if (board != null) board.CardRevealed -= HandleCardRevealed;
        board = null;
    }

    private void BindBoard()
    {
        if (board != null) return;
        board = FindAnyObjectByType<CardBoardController>();
        if (board != null) board.CardRevealed += HandleCardRevealed;
    }

    private void Update()
    {
        if (portrait == null) return;
        if (GameResultPanel.AnyShown) return;

        if (board == null) BindBoard();

        Sprite desired;
        if (reactionSprite != null) desired = reactionSprite;
        else desired = IsPointerOverCards() ? hoverSprite : idleSprite;

        if (desired == null || portrait.sprite == desired) return;

        portrait.sprite = desired;
        PlayJump();
    }

    /// <summary>翻牌出结果：按涨跌幅挑表情，保持 reactionSeconds 秒。</summary>
    private void HandleCardRevealed(float percent)
    {
        // 强强：无论涨跌，表情恒为大涨
        if (Kurumi.Core.AllModeEffects.CrazyFaceActive) percent = Mathf.Abs(percent) + bigMovePercent;

        Sprite pick;
        if (percent >= bigMovePercent) pick = gainSprite;
        else if (percent > 0f) pick = smugSprite;
        else if (percent <= -bigMovePercent) pick = crashSprite;
        else if (percent < 0f) pick = smallLossSprite;
        else pick = null;

        if (pick == null) return;

        reactionSprite = pick;
        if (reactionRoutine != null) StopCoroutine(reactionRoutine);
        reactionRoutine = StartCoroutine(ClearReactionAfter(reactionSeconds));
    }

    private IEnumerator ClearReactionAfter(float seconds)
    {
        float end = Time.unscaledTime + seconds;
        while (Time.unscaledTime < end) yield return null;
        reactionSprite = null;
        reactionRoutine = null;
    }

    /// <summary>让场上所有立绘弹一下（点击卡牌/按钮时用），不管贴图有没有变。</summary>
    public static void BounceAll()
    {
        foreach (var expr in FindObjectsByType<CharacterExpression>(FindObjectsInactive.Exclude))
            expr.PlayJump();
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
        if (!isActiveAndEnabled)
        {
            portrait.rectTransform.localScale = baseScale;
            return;
        }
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
