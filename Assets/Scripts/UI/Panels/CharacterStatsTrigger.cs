using GH.Game.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Kurumi.UI
{
    /// <summary>
    /// 让右下角立绘面板可点：点一下弹「小久的状态」。
    /// 可以随场景挂在立绘上（推荐，Inspector 里能看见），
    /// 也保留主菜单转场时的自动兜底接线。
    /// </summary>
    public class CharacterStatsTrigger : MonoBehaviour
    {
        private static CharacterStatsTrigger instance;

        private bool logged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (instance != null) return;

            var go = new GameObject("CharacterStatsTrigger");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<CharacterStatsTrigger>();
            SceneManager.sceneLoaded += instance.OnSceneLoaded;
            instance.TryHook();
        }

        private void OnEnable()
        {
            TryHook();
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            TryHook();
        }

        /// <summary>给立绘面板接上「点击 → 打开状态面板」。可重复调用，不会叠加监听。</summary>
        public void TryHook()
        {
            Transform target = FindPortrait();
            if (target == null) return;

            // 射线层决定点击落点：面板根是空 RectTransform，点不到，得挂到子图上。
            Transform host = target.childCount > 0 ? target.GetChild(0) : target;

            var hit = host.GetComponent<Image>();
            if (hit == null)
            {
                hit = host.gameObject.AddComponent<Image>();
                hit.color = new Color(0f, 0f, 0f, 0f);
            }

            hit.raycastTarget = true;

            foreach (var img in host.GetComponentsInChildren<Image>(true))
            {
                if (img == hit) continue;
                img.raycastTarget = false;
            }

            var button = host.GetComponent<Button>();
            if (button == null) button = host.gameObject.AddComponent<Button>();
            button.targetGraphic = hit;
            button.transition = Selectable.Transition.None;

            // 每次都先移再加：运行时监听不会被序列化，靠标记组件判断会漏绑。
            button.onClick.RemoveListener(CharacterStatsPanel.Show);
            button.onClick.AddListener(CharacterStatsPanel.Show);

            // 兜底：即使 Button 的 onClick 被别的东西吃掉，指针点击也直接开面板。
            if (host.GetComponent<StatsClickRelay>() == null)
                host.gameObject.AddComponent<StatsClickRelay>();

            // 清掉历史版本留下的标记组件，避免以后又被它挡住。
            var stale = host.GetComponent<StatsClickBinding>();
            if (stale != null) Destroy(stale);

            var frame = target.GetComponent<Image>();
            if (frame == null)
            {
                foreach (var img in target.GetComponentsInChildren<Image>(true))
                {
                    if (img.sprite != null && img.color.a > 0.5f) { frame = img; break; }
                }
            }

            if (frame != null)
            {
                var hover = host.GetComponent<HoverOutline>();
                if (hover == null) hover = host.gameObject.AddComponent<HoverOutline>();
                hover.SetTarget(frame);
            }

            if (host.GetComponent<UIPressEffect>() == null)
                host.gameObject.AddComponent<UIPressEffect>();

            if (!logged)
            {
                logged = true;
                Debug.Log("[CharacterStats] 立绘可点击（挂在 " + host.name + "）：点它查看小久的状态");
            }
        }

        private static Transform FindPortrait()
        {
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
                if (t.name.StartsWith("LivePlaceholder")) return t;
            return null;
        }
    }

    /// <summary>标记：这个按钮已经绑过「打开状态面板」的监听。</summary>
    public class StatsClickBinding : MonoBehaviour { }

    /// <summary>指针点击兜底：和 Button 挂在同一个物体上，点击必定打开状态面板。</summary>
    public class StatsClickRelay : MonoBehaviour, UnityEngine.EventSystems.IPointerClickHandler
    {
        public void OnPointerClick(UnityEngine.EventSystems.PointerEventData eventData)
        {
            CharacterStatsPanel.Show();
        }
    }
}
