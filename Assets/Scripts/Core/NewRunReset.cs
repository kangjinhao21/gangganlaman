using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Kurumi.Core
{
    /// <summary>统一管理新局和主菜单读档前的静态状态重置。</summary>
    public static class NewRunReset
    {
        private static bool preparedForScene;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetLifecycle()
        {
            preparedForScene = false;
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            bool gameScene = scene.name.StartsWith("CardTest") ||
                Object.FindAnyObjectByType<TimeController>() != null;
            if (!gameScene) return;
            bool skip = preparedForScene || Kurumi.Save.SaveSystem.PendingRestore;
            preparedForScene = false;
            if (!skip) ResetRunStatics();
        }

        // 主菜单显式调用。读档调用后再设置 PendingRestore=true。
        public static void PrepareNewRun()
        {
            Kurumi.Save.SaveSystem.PendingRestore = false;
            ResetRunStatics();
            preparedForScene = true;
        }

        private static void ResetRunStatics()
        {
            AllModeEffects.ResetForNewGame();
            AllInClock.ResetForNewGame();
            Kurumi.Economy.CreditEconomy.ResetForNewGame();
            ItemDailyLimit.ResetAll();
            ItemUsageLog.Clear();
            CardMarks.Reset();
            Kurumi.UI.AllInMode.ResumeAfterAction();
            Kurumi.UI.ClickGateOverlay.Close();
            GameMode.PendingNewRun = false;
        }
    }
}
