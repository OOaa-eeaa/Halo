using System.Diagnostics;
using System.Runtime.InteropServices;
using FocusCurtain.Models;
using FocusCurtain.Native;

namespace FocusCurtain.Core;

/// <summary>
/// 全局低级键盘与鼠标钩子管理器：
/// 1. 触控板双指上下滑动 / 鼠标滚轮 + 修饰键无极调光（5% 步进）
/// 2. 一键全局开关快捷键
/// 3. 按住偷看模式（Peek）
/// 4. 鼠标左键拖拽检测（辅助文件/窗口拖拽自动透明）
/// </summary>
internal sealed class InputHookManager : IDisposable
{
    private const int WheelStepThreshold = 100; // 兼容高精度触控板微步进与标准鼠标滚轮(120)
    private const int DragThresholdPixels = 20;

    private readonly AppSettings _settings;

    // 必须强引用委托，防止 GC 回收
    private readonly NativeMethods.LowLevelHookProc _keyboardProc;
    private readonly NativeMethods.LowLevelHookProc _mouseProc;

    private IntPtr _keyboardHook = IntPtr.Zero;
    private IntPtr _mouseHook = IntPtr.Zero;

    private bool _toggleKeyDown;
    private bool _pinKeyDown;
    private bool _isPeeking;
    private int _wheelAccumulator;
    private long _lastWheelTick;

    private bool _isLeftButtonDown;
    private bool _isMouseDragging;
    private bool _ignoreCurrentDrag;
    private POINT _leftDownPoint;
    private readonly IntPtr _ibeamCursor;
    private bool _disposed;

    /// <summary>在设置页录制快捷键时设为 true，暂停全局快捷键触发</summary>
    public bool IsSuspended { get; set; }

    public event Action? ToggleRequested;
    public event Action? PinRequested;
    public event Action<bool>? PeekStateChanged;
    public event Action<int>? DimStepRequested;
    public event Action<bool>? MouseDragStateChanged;

    public InputHookManager(AppSettings settings)
    {
        _settings = settings;
        _keyboardProc = KeyboardHookCallback;
        _mouseProc = MouseHookCallback;
        _ibeamCursor = NativeMethods.LoadCursor(IntPtr.Zero, NativeConstants.IDC_IBEAM);
    }

    public void Start()
    {
        if (_keyboardHook != IntPtr.Zero || _mouseHook != IntPtr.Zero)
            return;

        using Process curProc = Process.GetCurrentProcess();
        using ProcessModule? curMod = curProc.MainModule;
        IntPtr hMod = NativeMethods.GetModuleHandle(curMod?.ModuleName);

        _keyboardHook = NativeMethods.SetWindowsHookEx(NativeConstants.WH_KEYBOARD_LL, _keyboardProc, hMod, 0);
        _mouseHook = NativeMethods.SetWindowsHookEx(NativeConstants.WH_MOUSE_LL, _mouseProc, hMod, 0);
    }

    public void Stop()
    {
        if (_keyboardHook != IntPtr.Zero)
        {
            NativeMethods.UnhookWindowsHookEx(_keyboardHook);
            _keyboardHook = IntPtr.Zero;
        }

        if (_mouseHook != IntPtr.Zero)
        {
            NativeMethods.UnhookWindowsHookEx(_mouseHook);
            _mouseHook = IntPtr.Zero;
        }
    }

    /// <summary>
    /// 系统休眠唤醒 / 锁屏解锁后重新挂载底层钩子，防止长时间挂机后偶发失效
    /// </summary>
    public void ReinstallHooks()
    {
        if (_disposed) return;
        _toggleKeyDown = false;
        _pinKeyDown = false;
        _isPeeking = false;
        _isLeftButtonDown = false;
        _isMouseDragging = false;
        _ignoreCurrentDrag = false;
        Stop();
        Start();
    }

    private IntPtr KeyboardHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && !IsSuspended)
        {
            int msg = wParam.ToInt32();
            var info = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
            int vk = (int)info.vkCode;

            bool isKeyDown = msg == NativeConstants.WM_KEYDOWN || msg == NativeConstants.WM_SYSKEYDOWN;
            bool isKeyUp = msg == NativeConstants.WM_KEYUP || msg == NativeConstants.WM_SYSKEYUP;

            if (isKeyDown)
            {
                GetModifierStates(out bool ctrl, out bool alt, out bool shift, out bool win);

                // 1. 一键开关快捷键（防长按重复触发）
                if (_settings.ToggleHotkey.MatchesKeyPress(vk, ctrl, alt, shift, win))
                {
                    if (!_toggleKeyDown)
                    {
                        _toggleKeyDown = true;
                        ToggleRequested?.Invoke();
                    }
                    return new IntPtr(1); // 吞掉按键，避免向目标应用输入字符
                }

                // 2. Peek 按住偷看模式
                if (_settings.PeekHotkey.MatchesKeyPress(vk, ctrl, alt, shift, win))
                {
                    if (!_isPeeking)
                    {
                        _isPeeking = true;
                        PeekStateChanged?.Invoke(true);
                    }
                    return new IntPtr(1);
                }

                // 3. 钉住/取消钉住当前窗口快捷键（默认 Ctrl + Alt + P）
                if (_settings.PinHotkey.MatchesKeyPress(vk, ctrl, alt, shift, win))
                {
                    if (!_pinKeyDown)
                    {
                        _pinKeyDown = true;
                        PinRequested?.Invoke();
                    }
                    return new IntPtr(1);
                }
            }
            else if (isKeyUp)
            {
                if (_toggleKeyDown && _settings.ToggleHotkey.InvolvesKey(vk))
                {
                    _toggleKeyDown = false;
                }

                if (_pinKeyDown && _settings.PinHotkey.InvolvesKey(vk))
                {
                    _pinKeyDown = false;
                }

                if (_isPeeking && _settings.PeekHotkey.InvolvesKey(vk))
                {
                    _isPeeking = false;
                    PeekStateChanged?.Invoke(false);
                }
            }
        }

        return NativeMethods.CallNextHookEx(_keyboardHook, nCode, wParam, lParam);
    }

    private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && !IsSuspended)
        {
            int msg = wParam.ToInt32();

            if (msg == NativeConstants.WM_MOUSEWHEEL)
            {
                GetModifierStates(out bool ctrl, out bool alt, out bool shift, out bool win);

                if (_settings.ScrollDimModifiers.IsValidModifierBinding
                    && _settings.ScrollDimModifiers.MatchesModifiers(ctrl, alt, shift, win))
                {
                    var info = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
                    short delta = (short)((info.mouseData >> 16) & 0xFFFF);
                    ProcessWheelDelta(delta);
                    return new IntPtr(1); // 吞掉滚轮，防止背景页面缩放或滚动
                }
            }
            else if (msg == NativeConstants.WM_LBUTTONDOWN)
            {
                var info = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
                _isLeftButtonDown = true;
                _leftDownPoint = info.pt;
                // 若按下左键时光标为文本输入 I-Beam 光标，判定为划选文字，不触发拖拽透明防误触
                _ignoreCurrentDrag = IsCurrentCursorIBeam();
            }
            else if (msg == NativeConstants.WM_MOUSEMOVE)
            {
                if (_isLeftButtonDown && !_ignoreCurrentDrag && !_isMouseDragging && _settings.EnableDragAutoFade)
                {
                    var info = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
                    int dx = Math.Abs(info.pt.X - _leftDownPoint.X);
                    int dy = Math.Abs(info.pt.Y - _leftDownPoint.Y);
                    if (dx >= DragThresholdPixels || dy >= DragThresholdPixels)
                    {
                        _isMouseDragging = true;
                        MouseDragStateChanged?.Invoke(true);
                    }
                }
            }
            else if (msg == NativeConstants.WM_LBUTTONUP)
            {
                _isLeftButtonDown = false;
                _ignoreCurrentDrag = false;
                if (_isMouseDragging)
                {
                    _isMouseDragging = false;
                    MouseDragStateChanged?.Invoke(false);
                }
            }
        }

        return NativeMethods.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
    }

    private void ProcessWheelDelta(short delta)
    {
        if (delta == 0) return;

        long now = Environment.TickCount64;
        // 超过 400ms 未滑动或方向反转时清零累加器，保证手感干脆
        if (now - _lastWheelTick > 400 || (_wheelAccumulator != 0 && Math.Sign(_wheelAccumulator) != Math.Sign(delta)))
        {
            _wheelAccumulator = 0;
        }

        _lastWheelTick = now;
        _wheelAccumulator += delta;

        if (Math.Abs(_wheelAccumulator) >= WheelStepThreshold)
        {
            int steps = _wheelAccumulator / WheelStepThreshold;
            _wheelAccumulator %= WheelStepThreshold;

            // 向上滑（正值）增加暗度，向下滑（负值）减少暗度（支持自定义步进 5% / 10%）
            int stepPercent = Math.Clamp(_settings.DimStepPercent, 1, 25);
            DimStepRequested?.Invoke(steps * stepPercent);
        }
    }

    private static void GetModifierStates(out bool ctrl, out bool alt, out bool shift, out bool win)
    {
        ctrl = IsKeyDown(NativeConstants.VK_CONTROL);
        alt = IsKeyDown(NativeConstants.VK_MENU);
        shift = IsKeyDown(NativeConstants.VK_SHIFT);
        win = IsKeyDown(NativeConstants.VK_LWIN) || IsKeyDown(NativeConstants.VK_RWIN);
    }

    private static bool IsKeyDown(int vk)
    {
        return (NativeMethods.GetAsyncKeyState(vk) & 0x8000) != 0;
    }

    private bool IsCurrentCursorIBeam()
    {
        if (_ibeamCursor == IntPtr.Zero) return false;
        var info = new CURSORINFO { cbSize = Marshal.SizeOf<CURSORINFO>() };
        if (NativeMethods.GetCursorInfo(ref info) && (info.flags & NativeConstants.CURSOR_SHOWING) != 0)
        {
            return info.hCursor == _ibeamCursor;
        }

        return false;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Stop();
    }
}
