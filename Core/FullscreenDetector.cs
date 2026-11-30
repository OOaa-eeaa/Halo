using System.Runtime.InteropServices;
using FocusCurtain.Native;

namespace FocusCurtain.Core;

/// <summary>
/// 全屏应用检测器：识别全屏视频、游戏、PPT 演示、浏览器 F11 全屏等场景
/// </summary>
internal sealed class FullscreenDetector
{
    private readonly WindowInspector _inspector;

    public FullscreenDetector(WindowInspector inspector)
    {
        _inspector = inspector;
    }

    /// <summary>
    /// 判断指定前景窗口是否处于全屏独占/无边框全屏状态
    /// </summary>
    public bool IsFullscreenWindow(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || !NativeMethods.IsWindow(hwnd) || !NativeMethods.IsWindowVisible(hwnd))
            return false;

        if (NativeMethods.IsIconic(hwnd))
            return false;

        IntPtr hMonitor = NativeMethods.MonitorFromWindow(hwnd, NativeConstants.MONITOR_DEFAULTTONULL);
        if (hMonitor == IntPtr.Zero)
            return false;

        var monitorInfo = new MONITORINFOEX { cbSize = Marshal.SizeOf<MONITORINFOEX>() };
        if (!NativeMethods.GetMonitorInfo(hMonitor, ref monitorInfo))
            return false;

        RECT monitorRect = monitorInfo.rcMonitor;
        RECT workRect = monitorInfo.rcWork;

        if (!NativeMethods.GetWindowRect(hwnd, out RECT winRect) || winRect.IsEmpty)
            return false;

        // 判断窗口是否完整覆盖物理显示器（包含任务栏区域）
        const int tolerance = 2;
        bool coversFullMonitor = winRect.Left <= monitorRect.Left + tolerance
                              && winRect.Top <= monitorRect.Top + tolerance
                              && winRect.Right >= monitorRect.Right - tolerance
                              && winRect.Bottom >= monitorRect.Bottom - tolerance;

        if (!coversFullMonitor)
            return false;

        // 若任务栏处于自动隐藏模式（rcWork == rcMonitor），排除带标准标题栏+可调边框的普通最大化窗口
        bool taskbarAutoHidden = workRect.Left == monitorRect.Left
                              && workRect.Top == monitorRect.Top
                              && workRect.Right == monitorRect.Right
                              && workRect.Bottom == monitorRect.Bottom;

        if (taskbarAutoHidden)
        {
            long style = NativeMethods.GetWindowLongPtr(hwnd, NativeConstants.GWL_STYLE);
            bool hasStandardFrame = (style & NativeConstants.WS_CAPTION) == NativeConstants.WS_CAPTION
                                 && (style & NativeConstants.WS_THICKFRAME) == NativeConstants.WS_THICKFRAME;
            if (hasStandardFrame)
                return false;
        }

        // 确保不是桌面本身
        string className = _inspector.GetClassName(hwnd);
        if (string.Equals(className, "Progman", StringComparison.OrdinalIgnoreCase)
            || string.Equals(className, "WorkerW", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return true;
    }
}
