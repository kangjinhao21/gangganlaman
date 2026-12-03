using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GH.Game.UI
{
    /// <summary>
    /// 通用按钮手感：悬停轻微放大，按下回缩，松开回弹。
    /// 纯表现层，不改变按钮的 interactable 状态与点击流程。
    /// 注意：卡牌不要挂这个，卡牌的缩放由 CardFaceFlip 的翻转动画负责。
    /// </summary>
    [DisallowMultipleComponent]
    public class UIPressEffect : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        [SerializeField] private float hoverScale = 1.035f;
        [SerializeField] private float pressScale = 0.955f;
        [SerializeField] private float smooth = 16f;
        [SerializeField] private bool respectInteractable = true;

        private Selectable selectable;
        private Vector3 baseScale = Vector3.one;
        private float target = 1f;

        private void Awake()
        {
            selectable = GetComponent<Selectable>();
            baseScale = transform.localScale;
        }

        private bool Interactive => !respectInteractable || selectable == null || selectable.IsInteractable();

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (Interactive) target = hoverScale;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            target = 1f;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (Interactive) target = pressScale;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (Interactive) target = hoverScale;
        }

        private void OnDisable()
        {
            target = 1f;
            transform.localScale = baseScale;
        }

        private void LateUpdate()
        {
            Vector3 want = baseScale * target;
            if ((transform.localScale - want).sqrMagnitude < 1e-8f) return;
            float k = 1f - Mathf.Exp(-smooth * Time.unscaledDeltaTime);
            transform.localScale = Vector3.Lerp(transform.localScale, want, k);
        }
    }
}
