using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Kurumi.UI
{
    /// <summary>
    /// 腱鞘炎事件的独立按钮点击拦截器。
    /// 不再使用全屏遮罩。
    /// </summary>
    [DisallowMultipleComponent]
    public class ClickGateOverlay : MonoBehaviour,
        IPointerDownHandler,
        IPointerUpHandler,
        IPointerClickHandler
    {
        private static ClickGateOverlay instance;

        private readonly Dictionary<Button, ClickGateOverlay> gates =
            new Dictionary<Button, ClickGateOverlay>();

        private Button target;
        private bool running;
        private int requiredClicks = 3;
        private float window = 2.5f;

        private int clickCount;
        private float lastClickAt;
        private ClickGateOverlay lastTarget;

        public static bool Active =>
            instance != null && instance.running;

        // 兼容原有调用接口。
        public static void Open(
            IEnumerable<Button> buttons,
            int clicks = 3,
            float clickWindow = 2.5f)
        {
            Open(clicks, clickWindow);
        }

        // 开启腱鞘炎。
        public static void Open(
            int clicks = 3,
            float clickWindow = 2.5f)
        {
            if (instance == null)
            {
                var go = new GameObject("ClickGateManager");

                instance =
                    go.AddComponent<ClickGateOverlay>();
            }

            instance.ResetAllCounts();

            instance.requiredClicks =
                Mathf.Max(1, clicks);

            instance.window =
                Mathf.Max(0.2f, clickWindow);

            instance.running = true;

            instance.SyncButtons();
        }

        // 关闭腱鞘炎，恢复普通点击。
        public static void Close()
        {
            if (instance == null)
                return;

            instance.running = false;
            instance.ResetAllCounts();

            foreach (var gate in instance.gates.Values)
            {
                if (gate != null)
                    gate.gameObject.SetActive(false);
            }
        }

        private void Update()
        {
            // 只有管理器负责同步按钮。
            if (instance != this || !running)
                return;

            if (GameSession.IsOver ||
                GameResultPanel.AnyShown)
            {
                Close();
                return;
            }

            SyncButtons();
        }

        // 动态识别当前场景中的有效按钮。
        private void SyncButtons()
        {
            var pause = FindAnyObjectByType<PauseMenu>(
                FindObjectsInactive.Include);

            var expired = new List<Button>();

            foreach (var pair in gates)
            {
                if (pair.Key == null ||
                    pair.Value == null)
                {
                    expired.Add(pair.Key);
                }
            }

            foreach (var button in expired)
                gates.Remove(button);

            var buttons = FindObjectsByType<Button>(
                FindObjectsInactive.Exclude,
                FindObjectsSortMode.None);

            foreach (var button in buttons)
            {
                if (button == null)
                    continue;

                // 暂停菜单和存档槽位按钮不受限制。
                if (pause != null &&
                    pause.IsTendinitisExempt(button))
                {
                    if (gates.TryGetValue(
                        button, out var exemptGate))
                    {
                        if (exemptGate != null)
                            exemptGate.gameObject.SetActive(false);
                    }

                    continue;
                }

                if (!gates.TryGetValue(button, out var gate) ||
                    gate == null)
                {
                    gate = CreateGate(button);
                    gates[button] = gate;
                }

                if (!gate.gameObject.activeSelf)
                    gate.gameObject.SetActive(true);
            }
        }

        // 给每个按钮建立独立的透明接收层。
        private static ClickGateOverlay CreateGate(
            Button button)
        {
            var go = new GameObject(
                "TendinitisClickGate",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(LayoutElement),
                typeof(ClickGateOverlay));

            go.transform.SetParent(
                button.transform, false);

            go.transform.SetAsLastSibling();

            var rt = (RectTransform)go.transform;

            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var layout = go.GetComponent<LayoutElement>();
            layout.ignoreLayout = true;

            var image = go.GetComponent<Image>();

            image.color = Color.clear;
            image.raycastTarget = true;

            var gate = go.GetComponent<ClickGateOverlay>();

            gate.target = button;

            return gate;
        }

        // 接管按下与松开，使一次真实点击只进入一次计数。
        public void OnPointerDown(PointerEventData eventData)
        {
        }

        public void OnPointerUp(PointerEventData eventData)
        {
        }

        public void OnPointerClick(
            PointerEventData eventData)
        {
            if (!Active ||
                target == null ||
                !target.isActiveAndEnabled ||
                !target.IsInteractable() ||
                Time.timeScale <= 0f ||
                eventData.button !=
                    PointerEventData.InputButton.Left)
            {
                ResetCount();
                return;
            }

            var manager = instance;

            // 更换点击目标时清除上一按钮的计数。
            if (manager.lastTarget != this)
            {
                if (manager.lastTarget != null)
                    manager.lastTarget.ResetCount();

                ResetCount();
                manager.lastTarget = this;
            }

            float now = Time.unscaledTime;

            if (clickCount > 0 &&
                now - lastClickAt > manager.window)
            {
                ResetCount();
            }

            lastClickAt = now;
            clickCount++;

            if (clickCount < manager.requiredClicks)
            {
                SettlementToast.Notify(
                    $"还要再点 {manager.requiredClicks - clickCount} 下",
                    false);

                return;
            }

            // 第三次点击：先清除计数，再执行正常按钮逻辑。
            ResetCount();

            manager.lastTarget = null;

            target.OnPointerClick(eventData);
        }

        private void ResetCount()
        {
            clickCount = 0;
            lastClickAt = 0f;
        }

        private void ResetAllCounts()
        {
            lastTarget = null;

            foreach (var gate in gates.Values)
            {
                if (gate != null)
                    gate.ResetCount();
            }
        }

        private void OnDisable()
        {
            ResetCount();
        }

        private void OnDestroy()
        {
            if (instance != this)
                return;

            Close();

            foreach (var gate in gates.Values)
            {
                if (gate != null)
                    Destroy(gate.gameObject);
            }

            instance = null;
        }
    }
}