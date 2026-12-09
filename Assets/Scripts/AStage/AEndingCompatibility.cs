using System;
using System.Reflection;
using UnityEngine;

namespace Kurumi.UI
{
    public static class AEndingCompatibility
    {
        public static void ShowEnding(
            this GameResultPanel result,
            GameResultPanel.EndingKind kind,
            string title,
            string body,
            Color titleColor)
        {
            // 旧版仅兼容失败结局。
            if (kind != GameResultPanel.EndingKind.Bankruptcy)
                throw new NotSupportedException(
                    "旧结局入口仅兼容失败。");

            try
            {
                if (result != null)
                {
                    var method = typeof(GameResultPanel).GetMethod(
                        "HandleBankrupt",
                        BindingFlags.Instance |
                        BindingFlags.NonPublic);

                    if (method != null)
                    {
                        method.Invoke(result, null);
                        return;
                    }
                }

                Debug.LogError("[A] 旧版失败入口不存在。");
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }

            // 无法显示失败结局时，至少停止游戏逻辑。
            GameSession.SetOver("Bankruptcy");

            var gate = UnityEngine.Object
                .FindAnyObjectByType<AInteractionGate>();

            if (gate != null)
                gate.SetGameOver(true);
        }
    }
}