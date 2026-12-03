using System.Collections;
using UnityEngine;

namespace GH.Game.UI
{
    /// <summary>
    /// 面板/浮层出现动画：淡入 + 轻微放大回弹，或从上方滑入。
    /// 只接管"出现"，关闭仍由原脚本 SetActive(false) 负责，不改动任何业务逻辑。
    /// 会自动补一个 CanvasGroup 用于整体淡入。
    /// </summary>
    [DisallowMultipleComponent]
    public class UIPanelPopIn : MonoBehaviour
    {
        public enum Mode { Pop, SlideFromTop }

        [SerializeField] private Mode mode = Mode.Pop;
        [SerializeField] private float duration = 0.22f;
        [SerializeField] private float fromScale = 0.92f;
        [SerializeField] private float slideDistance = 42f;
        [SerializeField] private bool fade = true;

        private CanvasGroup group;
        private RectTransform rt;
        private Vector2 basePosition;
        private Vector3 baseScale;
        private Coroutine routine;
        private bool allowMove;

        private void Awake()
        {
            rt = transform as RectTransform;
            baseScale = transform.localScale;
            if (rt != null) basePosition = rt.anchoredPosition;
            allowMove = rt != null && rt.parent != null &&
                        rt.parent.GetComponent<UnityEngine.UI.LayoutGroup>() == null;

            group = GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        }

        private void OnEnable()
        {
            if (!gameObject.activeInHierarchy) return;
            if (routine != null) StopCoroutine(routine);
            if (!isActiveAndEnabled) return;
            routine = StartCoroutine(Play());
        }

        private void OnDisable()
        {
            if (routine != null) { StopCoroutine(routine); routine = null; }
            transform.localScale = baseScale;
            if (allowMove && rt != null) rt.anchoredPosition = basePosition;
            if (group != null) group.alpha = 1f;
        }

        private IEnumerator Play()
        {
            float t = 0f;
            if (group != null) group.alpha = fade ? 0f : 1f;

            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / duration);
                float ease = 1f - Mathf.Pow(1f - k, 3f);          // ease-out cubic
                float overshoot = 1f + 0.035f * Mathf.Sin(k * Mathf.PI);

                if (mode == Mode.Pop)
                {
                    float s = Mathf.LerpUnclamped(fromScale, 1f, ease) * overshoot;
                    transform.localScale = baseScale * s;
                }
                else if (allowMove && rt != null)
                {
                    rt.anchoredPosition = basePosition + new Vector2(0f, (1f - ease) * slideDistance);
                }

                if (group != null && fade) group.alpha = Mathf.Clamp01(k * 1.6f);
                yield return null;
            }

            transform.localScale = baseScale;
            if (rt != null) rt.anchoredPosition = basePosition;
            if (group != null) group.alpha = 1f;
            routine = null;
        }
    }
}
