using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Kurumi.UI
{
    /// <summary>
    /// 给右下角立绘面板挂一个点击区域：点一下就弹「小久的状态」。
    /// 场景里不用手动接线，进入游戏场景时自动挂上。
    /// </summary>
    public class CharacterStatsTrigger : MonoBehaviour
    {
        private static bool installed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (installed) return;

            Transform target = null;
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            {
                if (t.name.StartsWith("LivePlaceholder(小久的颜艺面板)")) { target = t; break; }
            }

            if (target == null) return;

            installed = true;

            var trigger = target.gameObject.GetComponent<Button>();
            if (trigger == null)
            {
                trigger = target.gameObject.AddComponent<Button>();
                trigger.transition = Selectable.Transition.None;
            }

            // 面板里的立绘 Image 会吃掉点击，这里统一放行给外层按钮
            foreach (var img in target.GetComponentsInChildren<Image>(true))
            {
                if (img.gameObject == target.gameObject) continue;
                img.raycastTarget = false;
            }

            trigger.onClick.AddListener(CharacterStatsPanel.Show);
            Debug.Log("[CharacterStats] 立绘面板已可点击，点击查看小久的状态");
        }
    }
}
