using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using FocusCurtain.Models;
using FocusCurtain.Native;

namespace FocusCurtain.Core;

/// <summary>
/// 窗口检查与分析器：负责系统组件白名单识别、父子窗口链追溯（GW_OWNER）、同应用窗口枚举
/// </summary>
internal sealed class WindowInspector
{
    private readonly uint _ownProcessId = (uint)Environment.ProcessId;

    // 桌面类名
    private static readonly HashSet<string> DesktopClassNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Progman",
        "WorkerW"
    };

    // 系统组件与输入法窗口类名（永不遮挡、不触发误切）
    private static readonly HashSet<string> SystemClassNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Shell_TrayWnd",
        "Shell_SecondaryTrayWnd",
        "TrayNotifyWnd",
        "NotifyIconOverflowWindow",
        "TopLevelWindowForOverflowXamlIsland",
        "XamlExplorerHostIslandWindow",
        "MultitaskingViewFrame",
        "ForegroundStaging",
        "TaskListThumbnailWnd",
        "DV2ControlHost",
        "Windows.UI.Core.CoreWindow",
        "IME",
        "MSCTFIME UI",
        "CicMarshalWndClass",
        "SoGou_Candidate",
        "Sogou_TSF_UI",
        "BaiduIME_Candidate",
        "QQPinyin_Candidate"
    };

    // 系统 Shell 与输入法进程名
    private static readonly HashSet<string> SystemProcessNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "StartMenuExperienceHost",
        "SearchHost",
        "SearchApp",
        "ShellExperienceHost",
        "TextInputHost",
        "ChsIME",
        "ctfmon",
        "LockApp"
    };

    /// <summary>
    /// 分类当前前景窗口，判断是否属于桌面、系统组件、白名单应用或普通窗口
    /// </summary>
    public WindowCategory ClassifyWindow(IntPtr hwnd, IReadOnlyCollection<string> excludedProcesses)
    {
        if (hwnd == IntPtr.Zero || !NativeMethods.IsWindow(hwnd))
            return WindowCategory.SystemOrIgnored;

        if (hwnd == NativeMethods.GetShellWindow() || hwnd == NativeMethods.GetDesktopWindow())
            return WindowCategory.Desktop;

        NativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
        if (pid == _ownProcessId)
            return WindowCategory.SystemOrIgnored;

        string className = GetClassName(hwnd);
        if (DesktopClassNames.Contains(className))
            return WindowCategory.Desktop;

        if (SystemClassNames.Contains(className) || IsImeClassName(className))
            return WindowCategory.SystemOrIgnored;

        string? processName = GetProcessNameById(pid);
        if (!string.IsNullOrEmpty(processName))
        {
            if (SystemProcessNames.Contains(processName))
                return WindowCategory.SystemOrIgnored;

            if (IsProcessExcluded(processName, excludedProcesses))
                return WindowCategory.WhitelistedApp;
        }

        return WindowCategory.Normal;
    }

    /// <summary>
    /// 获取需要保持高亮的窗口列表（按 Z-Order 从上到下排列）
    /// 包含：当前激活窗口 + GW_OWNER 父子窗口保护 + 同应用联动窗口
    /// </summary>
    public List<IntPtr> GetHighlightedWindows(
        IntPtr foregroundHwnd,
        HighlightMode mode,
        IReadOnlySet<IntPtr> overlayHandles)
    {
        var result = new List<IntPtr>();
        if (foregroundHwnd == IntPtr.Zero || !NativeMethods.IsWindow(foregroundHwnd))
            return result;

        // 归一化到顶层根窗口
        IntPtr rootHwnd = NativeMethods.GetAncestor(foregroundHwnd, NativeConstants.GA_ROOT);
        if (rootHwnd != IntPtr.Zero)
        {
            foregroundHwnd = rootHwnd;
        }

        NativeMethods.GetWindowThreadProcessId(foregroundHwnd, out uint targetPid);
        string? targetProcessName = GetProcessNameById(targetPid);

        // UWP 宿主进程 ApplicationFrameHost 承载多个不同应用，避免误将所有 UWP 应用联动高亮
        bool groupBySameProcess = mode == HighlightMode.SameApplication
            && !string.Equals(targetProcessName, "ApplicationFrameHost", StringComparison.OrdinalIgnoreCase);

        // 1. 收集父子窗口保护链（通过 GW_OWNER 向上追溯，确保弹窗弹出时父窗口不被变暗）
        var protectedSet = new HashSet<IntPtr> { foregroundHwnd };
        IntPtr current = foregroundHwnd;
        for (int depth = 0; depth < 16; depth++)
        {
            IntPtr owner = NativeMethods.GetWindow(current, NativeConstants.GW_OWNER);
            if (owner == IntPtr.Zero || !protectedSet.Add(owner))
                break;
            current = owner;
        }

        // 1b. 弹窗/下拉筛选框保护（解决 WPS 表格筛选框、Qt/Office 浮窗未设置 GW_OWNER 导致主窗口变暗的问题）
        bool isPopupOrTransient = IsTransientPopupWindow(foregroundHwnd);
        bool protectSameProcessMainWindow = isPopupOrTransient
            && !string.Equals(targetProcessName, "ApplicationFrameHost", StringComparison.OrdinalIgnoreCase);

        // 2. 通过 EnumWindows 按 Z-Order 从高到低遍历所有顶层可见窗口
        bool foundMainWindowForPopup = false;
        NativeMethods.EnumWindows((hwnd, _) =>
        {
            if (overlayHandles.Contains(hwnd))
                return true;

            if (!IsWindowEligibleForHighlight(hwnd))
                return true;

            bool shouldHighlight = false;

            if (protectedSet.Contains(hwnd))
            {
                shouldHighlight = true;
            }
            else if (IsOwnedByAny(hwnd, protectedSet))
            {
                // 当前高亮窗口的可见子弹窗/工具浮窗同样保持高亮
                shouldHighlight = true;
            }
            else if (groupBySameProcess)
            {
                NativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
                if (pid == targetPid)
                {
                    shouldHighlight = true;
                }
            }
            else if (protectSameProcessMainWindow && !foundMainWindowForPopup)
            {
                // 单窗口模式下，若当前焦点是 WPS 筛选小框等临时弹窗，自动保护同进程最上层的主窗口
                NativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
                if (pid == targetPid && !IsTransientPopupWindow(hwnd))
                {
                    shouldHighlight = true;
                    foundMainWindowForPopup = true;
                }
            }

            if (shouldHighlight)
            {
                result.Add(hwnd);
            }

            return true;
        }, IntPtr.Zero);

        // 兜底：确保前台窗口自身在列表中
        if (result.Count == 0 && IsWindowEligibleForHighlight(foregroundHwnd))
        {
            result.Add(foregroundHwnd);
        }

        return result;
    }

    /// <summary>
    /// 判断窗口是否适合参与高亮（可见、未最小化、未被 DWM 隐藏/虚拟桌面遮蔽、非系统组件、非空尺寸）
    /// </summary>
    public bool IsWindowEligibleForHighlight(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || !NativeMethods.IsWindow(hwnd))
            return false;

        if (!NativeMethods.IsWindowVisible(hwnd) || NativeMethods.IsIconic(hwnd))
            return false;

        if (IsWindowCloaked(hwnd))
            return false;

        string className = GetClassName(hwnd);
        if (DesktopClassNames.Contains(className) || SystemClassNames.Contains(className) || IsImeClassName(className))
            return false;

        RECT rect = GetWindowBounds(hwnd);
        if (rect.Width < 16 || rect.Height < 16)
            return false;

        return true;
    }

    /// <summary>
    /// 获取所有处于“始终保持高亮”白名单中的可见顶层窗口（按 Z-Order 从高到低）
    /// </summary>
    public List<IntPtr> GetAlwaysBrightWindows(
        IReadOnlyCollection<string> alwaysBrightProcesses,
        IReadOnlySet<IntPtr> overlayHandles)
    {
        var result = new List<IntPtr>();
        if (alwaysBrightProcesses.Count == 0)
            return result;

        NativeMethods.EnumWindows((hwnd, _) =>
        {
            if (overlayHandles.Contains(hwnd))
                return true;

            if (!IsWindowEligibleForHighlight(hwnd))
                return true;

            string? procName = GetProcessName(hwnd);
            if (!string.IsNullOrEmpty(procName) && IsProcessExcluded(procName, alwaysBrightProcesses))
            {
                result.Add(hwnd);
            }

            return true;
        }, IntPtr.Zero);

        return result;
    }

    /// <summary>
    /// 按 Z-Order 从上到下寻找当前最顶层的可见普通应用窗口（用于顶层窗口关闭/最小化后自动顺延高亮）
    /// </summary>
    public IntPtr FindTopMostNormalWindow(
        IReadOnlySet<IntPtr> overlayHandles,
        IReadOnlyCollection<string> excludedProcesses)
    {
        IntPtr found = IntPtr.Zero;
        NativeMethods.EnumWindows((hwnd, _) =>
        {
            if (overlayHandles.Contains(hwnd))
                return true;

            if (!IsWindowEligibleForHighlight(hwnd))
                return true;

            WindowCategory cat = ClassifyWindow(hwnd, excludedProcesses);
            if (cat == WindowCategory.Normal || cat == WindowCategory.WhitelistedApp)
            {
                found = hwnd;
                return false; // 已找到最上层有效窗口，停止遍历
            }

            return true;
        }, IntPtr.Zero);

        return found;
    }

    /// <summary>
    /// 判断窗口是否为临时弹窗/下拉筛选框（如 WPS 表格筛选框、Qt/Office 下拉菜单、无标题栏小浮窗）
    /// </summary>
    public bool IsTransientPopupWindow(IntPtr hwnd)
    {
        long style = NativeMethods.GetWindowLongPtr(hwnd, NativeConstants.GWL_STYLE);
        long exStyle = NativeMethods.GetWindowLongPtr(hwnd, NativeConstants.GWL_EXSTYLE);

        if ((exStyle & NativeConstants.WS_EX_TOOLWINDOW) != 0)
            return true;

        bool isPopup = (style & NativeConstants.WS_POPUP) != 0;
        bool hasMaximize = (style & NativeConstants.WS_MAXIMIZEBOX) != 0;
        bool hasThickFrame = (style & NativeConstants.WS_THICKFRAME) != 0;

        if (isPopup && !hasMaximize && !hasThickFrame)
            return true;

        // 无最大化按钮且尺寸偏小的浮动框（例如 WPS 自定义筛选弹窗）
        if (!hasMaximize)
        {
            RECT rect = GetWindowBounds(hwnd);
            if (rect.Width < 560 && rect.Height < 680)
                return true;
        }

        return false;
    }

    public bool IsWindowTopmost(IntPtr hwnd)
    {
        long exStyle = NativeMethods.GetWindowLongPtr(hwnd, NativeConstants.GWL_EXSTYLE);
        return (exStyle & NativeConstants.WS_EX_TOPMOST) != 0;
    }

    public bool IsWindowCloaked(IntPtr hwnd)
    {
        int hr = NativeMethods.DwmGetWindowAttribute(
            hwnd,
            NativeConstants.DWMWA_CLOAKED,
            out int cloaked,
            Marshal.SizeOf<int>());

        return hr == 0 && cloaked != 0;
    }

    public RECT GetWindowBounds(IntPtr hwnd)
    {
        int hr = NativeMethods.DwmGetWindowAttribute(
            hwnd,
            NativeConstants.DWMWA_EXTENDED_FRAME_BOUNDS,
            out RECT dwmRect,
            Marshal.SizeOf<RECT>());

        if (hr == 0 && !dwmRect.IsEmpty)
            return dwmRect;

        NativeMethods.GetWindowRect(hwnd, out RECT rect);
        return rect;
    }

    public string GetClassName(IntPtr hwnd)
    {
        var sb = new StringBuilder(256);
        int len = NativeMethods.GetClassName(hwnd, sb, sb.Capacity);
        return len > 0 ? sb.ToString() : string.Empty;
    }

    public string? GetProcessName(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return null;
        NativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
        return GetProcessNameById(pid);
    }

    private static string? GetProcessNameById(uint pid)
    {
        if (pid == 0) return null;
        try
        {
            using var proc = Process.GetProcessById((int)pid);
            return proc.ProcessName;
        }
        catch
        {
            return null;
        }
    }

    private static bool IsOwnedByAny(IntPtr hwnd, HashSet<IntPtr> targets)
    {
        IntPtr current = hwnd;
        for (int depth = 0; depth < 16; depth++)
        {
            IntPtr owner = NativeMethods.GetWindow(current, NativeConstants.GW_OWNER);
            if (owner == IntPtr.Zero)
                return false;
            if (targets.Contains(owner))
                return true;
            current = owner;
        }

        return false;
    }

    private static bool IsImeClassName(string className)
    {
        if (string.IsNullOrEmpty(className)) return false;
        return className.Contains("IME", StringComparison.OrdinalIgnoreCase)
            || className.Contains("Candidate", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsProcessExcluded(string processName, IReadOnlyCollection<string> excludedProcesses)
    {
        if (excludedProcesses.Count == 0) return false;

        string withExe = processName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? processName
            : processName + ".exe";

        foreach (string item in excludedProcesses)
        {
            if (string.Equals(item, processName, StringComparison.OrdinalIgnoreCase)
                || string.Equals(item, withExe, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
