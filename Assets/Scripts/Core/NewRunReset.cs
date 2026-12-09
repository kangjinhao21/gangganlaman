using UnityEngine;
using Object = UnityEngine.Object;

namespace Kurumi.Core
{
    /// <summary>
    /// 新开一局时清掉「不随场景重载」的静态状态。
    /// 两条入口：
    /// 1) 场景加载钩子：任何进入游戏场景的加载都会兜底清一次（读档除外，用 SaveSystem.PendingRestore 区分）；
    /// 2) PrepareNewRun()：A 侧在主菜单点新游戏时显式调用，顺带清每日限购 / 使用记录 / ALL IN 交互状态。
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

            ResetRunStatics();
        }

        /// <summary>A 侧显式入口：点「新游戏」后、加载场景前调用。</summary>
        public static void PrepareNewRun()
        {
            ResetRunStatics();

            // 清每日限购与使用记录（历史道具台账）
            ItemDailyLimit.ResetAll();
            ItemUsageLog.Clear();

            // 清掉残留的 ALL IN 交互状态
            Kurumi.UI.AllInMode.ResumeAfterAction();
            Kurumi.UI.ClickGateOverlay.Close();

            GameMode.PendingNewRun = false;
        }

        private static void ResetRunStatics()
        {
            GameMode.PendingNewRun = false;
            AllModeEffects.ResetForNewGame();
            AllInClock.ResetForNewGame();
        }
    }
}
