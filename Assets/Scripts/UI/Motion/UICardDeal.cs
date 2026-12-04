using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GH.Game.UI
{
    /// <summary>
    /// 卡牌发牌动画：建牌时按生成顺序依次弹入（缩放回弹 + 轻微横向压扁感）。
    /// 只改 localScale —— 卡牌的 anchoredPosition 由 GridLayoutGroup 负责，绝不能碰。
    /// 翻转动画由 CardFaceFlip 负责；悬停/按下的缩放手感也在这里统一处理，
    /// 避免多个脚本同时抢 localScale 导致"有的牌大有的牌小"。
    /// </summary>
    [DisallowMultipleComponent]
    public class UICardDeal : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        [SerializeField] private float fromScale = 0.55f;
        [SerializeField] private float duration = 0.28f;
        [SerializeField] private float stagger = 0.04f;

        [Header("悬停手感（和普通按钮一致）")]
        [SerializeField] private float hoverScale = 1.035f;
        [SerializeField] private float pressScale = 0.955f;
        [SerializeField] private float hoverSmooth = 16f;

        private static int s_frame;
        private static int s_index;

        private Vector3 baseScale = Vector3.one;
        private Coroutine routine;
        private CardFaceFlip flip;
        private float hoverTarget = 1f;
        private float hoverCurrent = 1f;

        private void Awake()
        {
            baseScale = transform.localScale;
            flip = GetComponent<CardFaceFlip>();
        }

        private void OnEnable()
        {
            if (Time.frameCount != s_frame) { s_frame = Time.frameCount; s_index = 0; }
            int index = s_index++;

            if (flip != null && flip.IsRevealed) { transform.localScale = baseScale; return; }

            if (routine != null) StopCoroutine(routine);
            if (!isActiveAndEnabled) { transform.localScale = baseScale; return; }
            routine = StartCoroutine(Play(index * stagger));
        }

        private void OnDisable()
        {
            if (routine != null) { StopCoroutine(routine); routine = null; }
            hoverTarget = 1f;
            hoverCurrent = 1f;
            transform.localScale = baseScale;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            hoverTarget = hoverScale;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            hoverTarget = 1f;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            hoverTarget = pressScale;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            hoverTarget = hoverScale;
        }

        private void LateUpdate()
        {
            // 发牌动画/翻转动画期间，缩放由它们负责，这里不要插手
            if (routine != null) return;
            if (flip != null && flip.IsAnimating) return;

            float k = 1f - Mathf.Exp(-hoverSmooth * Time.unscaledDeltaTime);
            hoverCurrent = Mathf.Lerp(hoverCurrent, hoverTarget, k);

            Vector3 want = baseScale * hoverCurrent;
            if ((transform.localScale - want).sqrMagnitude < 1e-8f) return;
            transform.localScale = want;
        }

        private IEnumerator Play(float delay)
        {
            transform.localScale = baseScale * fromScale;

            float wait = 0f;
            while (wait < delay) { wait += Time.unscaledDeltaTime; yield return null; }

            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / duration);
                float ease = 1f - Mathf.Pow(1f - k, 3f);
                float s = Mathf.LerpUnclamped(fromScale, 1f, ease) * (1f + 0.06f * Mathf.Sin(k * Mathf.PI));
                transform.localScale = baseScale * s;
                yield return null;
            }

            transform.localScale = baseScale;
            routine = null;
        }
    }
}
