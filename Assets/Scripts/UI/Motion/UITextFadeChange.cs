using System.Collections;
using TMPro;
using UnityEngine;

namespace GH.Game.UI
{
    /// <summary>
    /// 文本换行时的淡入+上浮：用于事件公告这类"一句话突然换内容"的地方，
    /// 让文字不是硬切而是轻轻浮出来。只改 alpha 和 anchoredPosition，动完还原。
    /// </summary>
    [DisallowMultipleComponent]
    public class UITextFadeChange : MonoBehaviour
    {
        [SerializeField] private TMP_Text label;
        [SerializeField] private float duration = 0.24f;
        [SerializeField] private float rise = 10f;

        private RectTransform rt;
        private Vector2 basePosition;
        private string lastText;
        private Coroutine routine;
        private bool allowMove;

        private void Awake()
        {
            if (label == null) label = GetComponent<TMP_Text>();
            rt = transform as RectTransform;
            if (rt != null) basePosition = rt.anchoredPosition;
            // 父级有 LayoutGroup 时位置归布局管，不能动，只做淡入
            allowMove = rt != null && rt.parent != null &&
                        rt.parent.GetComponent<UnityEngine.UI.LayoutGroup>() == null;
            if (label != null) lastText = label.text;
        }

        private void LateUpdate()
        {
            if (label == null || label.text == lastText) return;
            lastText = label.text;
            if (!isActiveAndEnabled) return;
            if (routine != null) StopCoroutine(routine);
            routine = StartCoroutine(Play());
        }

        private void OnDisable()
        {
            if (routine != null) { StopCoroutine(routine); routine = null; }
            if (label != null) label.alpha = 1f;
            if (allowMove) rt.anchoredPosition = basePosition;
        }

        private IEnumerator Play()
        {
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / duration);
                float ease = 1f - Mathf.Pow(1f - k, 3f);
                if (label != null) label.alpha = ease;
                if (allowMove) rt.anchoredPosition = basePosition + new Vector2(0f, -(1f - ease) * rise);
                yield return null;
            }
            if (label != null) label.alpha = 1f;
            if (allowMove) rt.anchoredPosition = basePosition;
            routine = null;
        }
    }
}
