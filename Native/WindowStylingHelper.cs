using System.Runtime.InteropServices;

namespace FocusCurtain.Native;

/// <summary>
/// 统一应用 Win10（含 1903/1909 兜底）与 Win11 暗色标题栏及圆角
/// </summary>
internal static class WindowStylingHelper
{
    public static void ApplyDarkTitleBarAndRounding(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;

        int dark = 1;
        int hr = NativeMethods.DwmSetWindowAttribute(
            hwnd,
            NativeConstants.DWMWA_USE_IMMERSIVE_DARK_MODE,
            ref dark,
            Marshal.SizeOf<int>());

        // Win10 1903/1909 旧版回退属性 19
        if (hr != 0)
        {
            NativeMethods.DwmSetWindowAttribute(
                hwnd,
                NativeConstants.DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1,
                ref dark,
                Marshal.SizeOf<int>());
        }

        // Win11 圆角（Win10 上会安全忽略）
        int round = NativeConstants.DWMWCP_ROUND;
        NativeMethods.DwmSetWindowAttribute(
            hwnd,
            NativeConstants.DWMWA_WINDOW_CORNER_PREFERENCE,
            ref round,
            Marshal.SizeOf<int>());
    }
}
