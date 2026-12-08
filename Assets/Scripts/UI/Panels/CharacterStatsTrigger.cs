using GH.Game.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Kurumi.UI
{
    /// <summary>
    /// 让右下角立绘面板可点：点一下弹「小久的状态」。
    /// 主菜单场景里没有立绘，所以挂在场景加载回调上，每次进游戏场景都尝试接线一次。
    /// </summary>
    public class CharacterStatsTrigger : MonoBehaviour
    {
        private static CharacterStatsTrigger instance;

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

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            TryHook();
        }

        private void TryHook()
        {
            Transform target = null;
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            {
                if (t.name.StartsWith("LivePlaceholder(小久的颜艺面板)")) { target = t; break; }
            }

            if (target == null) return;

            // 按钮挂在立绘面板的第一个子节点上（面板根是空 RectTransform，挂根部点不到）。
            Transform host = target.childCount > 0 ? target.GetChild(0) : target;
            if (host.GetComponent<Button>() != null) return;

            // 子节点里立绘 Image 会吃掉点击：给它自己补透明射线层，别的子 Image 关掉 raycast。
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

            var button = host.gameObject.AddComponent<Button>();
            button.targetGraphic = hit;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(CharacterStatsPanel.Show);

            // 和其他按钮一样：悬停时给立绘外框描一圈边，按下时轻微缩放。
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

            Debug.Log("[CharacterStats] 立绘可点击（挂在 " + host.name + "）：点它查看小久的状态");
        }
    }
}
