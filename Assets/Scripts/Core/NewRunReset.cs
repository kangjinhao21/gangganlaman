using UnityEngine;
using Object = UnityEngine.Object;

namespace Kurumi.Core
{
    /// <summary>
    /// 新开一局时清掉「不随场景重载」的静态状态。
    /// 由 MainMenu.BeginRun 置位 GameMode.PendingNewRun，这里在游戏场景加载前消费一次。
    /// </summary>
    public static class NewRunReset
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            // 游戏场景 == 有 TimeController 的场景（主菜单/读档场景都没有）
            bool gameScene = scene.name.StartsWith("CardTest")
                             || Object.FindAnyObjectByType<TimeController>() != null;
            if (!gameScene) return;

            // 读档：保留存档里的静态状态（Apply 在 2 帧后才写）
            if (Kurumi.Save.SaveSystem.PendingRestore) return;

            GameMode.PendingNewRun = false;
            AllModeEffects.ResetForNewGame();
            AllInClock.ResetForNewGame();
        }
    }
}
