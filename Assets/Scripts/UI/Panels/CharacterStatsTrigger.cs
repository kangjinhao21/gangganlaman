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
            if (target.GetComponent<Button>() != null) return;

            // 立绘面板本身是空 RectTransform，子物体的 Image 还要挡点击，
            // 所以给它补一层透明 Image 当射线接收面，再把子物体的 raycast 关掉。
            var hit = target.GetComponent<Image>();
            if (hit == null)
            {
                hit = target.gameObject.AddComponent<Image>();
                hit.color = new Color(0f, 0f, 0f, 0f);
                hit.raycastTarget = true;
            }

            foreach (var img in target.GetComponentsInChildren<Image>(true))
            {
                if (img.gameObject == target.gameObject) continue;
                img.raycastTarget = false;
            }

            var button = target.gameObject.AddComponent<Button>();
            button.targetGraphic = hit;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(CharacterStatsPanel.Show);

            Debug.Log("[CharacterStats] 立绘面板已可点击：点它查看小久的状态");
        }
    }
}
