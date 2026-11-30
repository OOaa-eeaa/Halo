using FocusCurtain.Native;

namespace FocusCurtain.Core;

/// <summary>
/// 基于 SetWinEventHook 的全局窗口事件监听器
/// </summary>
internal sealed class WindowEventListener : IDisposable
{
    private readonly List<IntPtr> _hooks = new();

    // 必须持有委托强引用，防止被 GC 回收导致非托管回调崩溃
    private readonly NativeMethods.WinEventDelegate _winEventProc;
    private bool _disposed;

    public event Action<IntPtr>? ForegroundChanged;
    public event Action<IntPtr>? WindowLocationChanged;
    public event Action<IntPtr>? WindowStateChanged;
    public event Action? DragMoveStarted;
    public event Action? DragMoveEnded;

    public WindowEventListener()
    {
        _winEventProc = OnWinEvent;
    }

    public void Start()
    {
        if (_hooks.Count > 0)
            return;

        uint flags = NativeConstants.WINEVENT_OUTOFCONTEXT | NativeConstants.WINEVENT_SKIPOWNPROCESS;

        // 1. 前景焦点切换
        InstallHook(NativeConstants.EVENT_SYSTEM_FOREGROUND, NativeConstants.EVENT_SYSTEM_FOREGROUND, flags);

        // 2. 窗口拖动/调整大小开始与结束
        InstallHook(NativeConstants.EVENT_SYSTEM_MOVESIZESTART, NativeConstants.EVENT_SYSTEM_MOVESIZEEND, flags);

        // 2b. 系统级拖放（文件拖拽）开始与结束
        InstallHook(NativeConstants.EVENT_SYSTEM_DRAGDROPSTART, NativeConstants.EVENT_SYSTEM_DRAGDROPEND, flags);

        // 3. 窗口最小化与恢复
        InstallHook(NativeConstants.EVENT_SYSTEM_MINIMIZESTART, NativeConstants.EVENT_SYSTEM_MINIMIZEEND, flags);

        // 4. 窗口销毁/显示/隐藏
        InstallHook(NativeConstants.EVENT_OBJECT_DESTROY, NativeConstants.EVENT_OBJECT_HIDE, flags);

        // 5. 窗口位置/尺寸变化（用于实时跟踪跨屏拖动）
        InstallHook(NativeConstants.EVENT_OBJECT_LOCATIONCHANGE, NativeConstants.EVENT_OBJECT_LOCATIONCHANGE, flags);
    }

    private void InstallHook(uint eventMin, uint eventMax, uint flags)
    {
        IntPtr hook = NativeMethods.SetWinEventHook(
            eventMin,
            eventMax,
            IntPtr.Zero,
            _winEventProc,
            0,
            0,
            flags);

        if (hook != IntPtr.Zero)
        {
            _hooks.Add(hook);
        }
    }

    private void OnWinEvent(
        IntPtr hWinEventHook,
        uint eventType,
        IntPtr hwnd,
        int idObject,
        int idChild,
        uint dwEventThread,
        uint dwmsEventTime)
    {
        if (hwnd == IntPtr.Zero)
            return;

        switch (eventType)
        {
            case NativeConstants.EVENT_SYSTEM_FOREGROUND:
                ForegroundChanged?.Invoke(hwnd);
                break;

            case NativeConstants.EVENT_SYSTEM_MOVESIZESTART:
            case NativeConstants.EVENT_SYSTEM_DRAGDROPSTART:
                DragMoveStarted?.Invoke();
                break;

            case NativeConstants.EVENT_SYSTEM_MOVESIZEEND:
                DragMoveEnded?.Invoke();
                WindowLocationChanged?.Invoke(hwnd);
                break;

            case NativeConstants.EVENT_SYSTEM_DRAGDROPEND:
                DragMoveEnded?.Invoke();
                break;

            case NativeConstants.EVENT_SYSTEM_MINIMIZESTART:
            case NativeConstants.EVENT_SYSTEM_MINIMIZEEND:
                WindowStateChanged?.Invoke(hwnd);
                break;

            case NativeConstants.EVENT_OBJECT_LOCATIONCHANGE:
                if (idObject == NativeConstants.OBJID_WINDOW && idChild == NativeConstants.CHILDID_SELF)
                {
                    WindowLocationChanged?.Invoke(hwnd);
                }
                break;

            case NativeConstants.EVENT_OBJECT_DESTROY:
            case NativeConstants.EVENT_OBJECT_SHOW:
            case NativeConstants.EVENT_OBJECT_HIDE:
                if (idObject == NativeConstants.OBJID_WINDOW && idChild == NativeConstants.CHILDID_SELF)
                {
                    WindowStateChanged?.Invoke(hwnd);
                }
                break;
        }
    }

    public void Stop()
    {
        foreach (IntPtr hook in _hooks)
        {
            if (hook != IntPtr.Zero)
            {
                NativeMethods.UnhookWinEvent(hook);
            }
        }

        _hooks.Clear();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Stop();
    }
}
