using System.Collections;
using UnityEngine;

namespace GH.Game.UI
{
    /// <summary>
    /// 卡牌发牌动画：建牌时按生成顺序依次弹入（缩放回弹 + 轻微横向压扁感）。
    /// 只改 localScale —— 卡牌的 anchoredPosition 由 GridLayoutGroup 负责，绝不能碰。
    /// 翻转动画由 CardFaceFlip 负责，两者互不干扰。
    /// </summary>
    [DisallowMultipleComponent]
    public class UICardDeal : MonoBehaviour
    {
        [SerializeField] private float fromScale = 0.55f;
        [SerializeField] private float duration = 0.28f;
        [SerializeField] private float stagger = 0.04f;

        private static int s_frame;
        private static int s_index;

        private Vector3 baseScale = Vector3.one;
        private Coroutine routine;

        private void Awake()
        {
            baseScale = transform.localScale;
        }

        private void OnEnable()
        {
            if (Time.frameCount != s_frame) { s_frame = Time.frameCount; s_index = 0; }
            int index = s_index++;

            var flip = GetComponent<CardFaceFlip>();
            if (flip != null && flip.IsRevealed) { transform.localScale = baseScale; return; }

            if (routine != null) StopCoroutine(routine);
            if (!isActiveAndEnabled) { transform.localScale = baseScale; return; }
            routine = StartCoroutine(Play(index * stagger));
        }

        private void OnDisable()
        {
            if (routine != null) { StopCoroutine(routine); routine = null; }
            transform.localScale = baseScale;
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
