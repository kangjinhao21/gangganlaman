using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Kurumi.UI
{
    /// <summary>
    /// 全屏透明接收层：接管一组按钮的点击，要求连点 N 下才真正触发。
    /// 由 ALL IN 的「腱鞘炎」事件调用 Open()，结束后 Close()。
    /// 不修改任何按钮自身的逻辑，只在最上层拦射线。
    /// </summary>
    [DisallowMultipleComponent]
    public class ClickGateOverlay : MonoBehaviour, IPointerClickHandler
    {
        private static ClickGateOverlay instance;

        private Image blocker;
        private readonly List<Button> targets = new List<Button>();
        private readonly Dictionary<Button, int> counts = new Dictionary<Button, int>();
        private int requiredClicks = 3;
        private float window = 2.5f;
        private readonly Dictionary<Button, float> lastClickAt = new Dictionary<Button, float>();

        public static bool Active => instance != null && instance.blocker != null && instance.blocker.enabled;

        /// <summary>开启拦截：接下来的点击只对 targets 里的按钮计数。</summary>
        public static void Open(IEnumerable<Button> buttons, int clicks = 3, float clickWindow = 2.5f)
        {
            if (buttons == null) return;
            EnsureInstance();
            if (instance == null || instance.blocker == null)
            {
                Debug.LogWarning("[ALL IN] 腱鞘炎拦截层初始化失败");
                return;
            }
            instance.targets.Clear();
            instance.counts.Clear();
            instance.lastClickAt.Clear();
            foreach (var b in buttons)
            {
                if (b == null || instance.targets.Contains(b)) continue;
                instance.targets.Add(b);
                instance.counts[b] = 0;
            }
            instance.requiredClicks = Mathf.Max(1, clicks);
            instance.window = Mathf.Max(0.2f, clickWindow);
            instance.blocker.enabled = true;
        }

        public static void Close()
        {
            if (instance == null) return;

            if (instance.blocker != null)
                instance.blocker.enabled = false;

            instance.targets.Clear();
            instance.counts.Clear();
            instance.lastClickAt.Clear();
        }

        private static void EnsureInstance()
        {
            if (instance != null) return;

            var canvas = Object.FindAnyObjectByType<Canvas>();
            if (canvas == null) return;

            var go = new GameObject("ClickGateOverlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(ClickGateOverlay));
            var rt = (RectTransform)go.transform;
            rt.SetParent(canvas.transform, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.SetAsLastSibling();

            instance = go.GetComponent<ClickGateOverlay>();
            instance.blocker = go.GetComponent<Image>();
            instance.blocker.sprite = null;
            instance.blocker.color = new Color(0f, 0f, 0f, 0f);
            instance.blocker.raycastTarget = true;
            instance.blocker.enabled = false;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (!Active) return;

            var button = FindTarget(eventData);
            if (button == null) return;

            float now = Time.unscaledTime;
            if (lastClickAt.TryGetValue(button, out var last) && now - last > window)
                counts[button] = 0;
            lastClickAt[button] = now;
            counts[button] = counts[button] + 1;

            if (counts[button] < requiredClicks)
            {
                SettlementToast.Notify($"还要再点 {requiredClicks - counts[button]} 下", false);
                return;
            }

            counts[button] = 0;
            button.onClick.Invoke();
        }

        private void OnDestroy()
        {
            if (instance == this)
                instance = null;
        }

        private Button FindTarget(PointerEventData eventData)
        {
            Camera cam = eventData.pressEventCamera;
            foreach (var b in targets)
            {
                if (b == null || !b.isActiveAndEnabled) continue;
                var rt = (RectTransform)b.transform;
                if (RectTransformUtility.RectangleContainsScreenPoint(rt, eventData.position, cam))
                    return b;
            }
            return null;
        }
    }
}
