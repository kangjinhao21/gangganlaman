using UnityEngine;

namespace Kurumi.Core
{
    public static class NewRunReset
    {
        public static void PrepareNewRun()
        {
            // 清除上一局的特殊效果。
            AllModeEffects.ResetForNewGame();
            AllInClock.ResetForNewGame();

            // 清除道具使用次数及历史台账。
            ItemDailyLimit.ResetAll();
            ItemUsageLog.Clear();

            // 清除特殊交互状态。
            Kurumi.UI.AllInMode.ResumeAfterAction();
            Kurumi.UI.ClickGateOverlay.Close();

            GameMode.PendingNewRun = false;
        }
    }
}