using UnityEngine;

namespace Kurumi.Core
{
    /// <summary>
    /// 新开一局时清掉「不随场景重载」的静态状态。
    /// 由 MainMenu.BeginRun 置位 GameMode.PendingNewRun，这里在游戏场景加载前消费一次。
    /// </summary>
    public static class NewRunReset
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void OnBeforeSceneLoad()
        {
            if (!GameMode.PendingNewRun)
                return;

            GameMode.PendingNewRun = false;

            AllModeEffects.ResetForNewGame();
            AllInClock.ResetForNewGame();
        }
    }
}
