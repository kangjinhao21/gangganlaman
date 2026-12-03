using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace GH.Game.UI
{
    /// <summary>
    /// 扣时间时给时间条一点反馈：轻微放大 + 泛白再回落。
    /// 通过 TimeController.TimeSpent 事件触发，不接管任何数值逻辑。
    /// </summary>
    [DisallowMultipleComponent]
    public class UITimeSpentFlash : MonoBehaviour
    {
        [SerializeField] private Image target;
        [SerializeField] private float duration = 0.18f;
        [SerializeField] private float scaleAmount = 1.02f;
        [SerializeField] private Color flashColor = new Color(1f, 0.93f, 0.72f, 1f);

        private TimeController timeController;
        private Color baseColor = Color.white;
        private Vector3 baseScale = Vector3.one;
        private Coroutine routine;

        private void Awake()
        {
            if (target == null) target = GetComponent<Image>();
            if (target != null) baseColor = target.color;
            baseScale = transform.localScale;
        }

        private void Start()
        {
            timeController = TimeController.Instance;
            if (timeController == null) timeController = FindAnyObjectByType<TimeController>();
            if (timeController != null) timeController.TimeSpent += HandleSpent;
        }

        private void OnDestroy()
        {
            if (timeController != null) timeController.TimeSpent -= HandleSpent;
        }

        private void HandleSpent(int cost)
        {
            if (!isActiveAndEnabled) return;
            if (routine != null) StopCoroutine(routine);
            routine = StartCoroutine(Flash());
        }

        private IEnumerator Flash()
        {
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / duration);
                float pulse = Mathf.Sin(k * Mathf.PI);
                transform.localScale = baseScale * (1f + (scaleAmount - 1f) * pulse);
                if (target != null) target.color = Color.Lerp(baseColor, flashColor, pulse * 0.85f);
                yield return null;
            }
            transform.localScale = baseScale;
            if (target != null) target.color = baseColor;
            routine = null;
        }
    }
}
