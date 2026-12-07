using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Kurumi.UI
{
    /// <summary>
    /// 让 Windows 播放器窗口可以拖动改变大小（允许最大化/最小化）。
    /// Player Settings 里的 Resizable Window 需要重新构建才生效，这里在运行时直接改窗口样式，
    /// 打包后立刻可用；非 Windows 平台或编辑器下不做任何事。
    /// </summary>
    public static class WindowResizer
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        private const int GWL_STYLE = -16;
        private const int WS_THICKFRAME = 0x00040000;
        private const int WS_MAXIMIZEBOX = 0x00010000;
        private const int WS_MINIMIZEBOX = 0x00020000;

        [DllImport("user32.dll")]
        private static extern IntPtr GetActiveWindow();

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hWnd, int index);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hWnd, int index, int value);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr insertAfter,
            int x, int y, int cx, int cy, uint flags);

        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_FRAMECHANGED = 0x0020;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Apply()
        {
            try
            {
                IntPtr hwnd = GetActiveWindow();
                if (hwnd == IntPtr.Zero) return;

                int style = GetWindowLong(hwnd, GWL_STYLE);
                style |= WS_THICKFRAME | WS_MAXIMIZEBOX | WS_MINIMIZEBOX;
                SetWindowLong(hwnd, GWL_STYLE, style);

                // 让 Windows 按新样式重画边框
                SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0,
                    SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_FRAMECHANGED);

                Debug.Log("[Window] 已开启可调整窗口大小");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Window] 开启可调整窗口失败：" + e.Message);
            }
        }
#endif
    }
}
