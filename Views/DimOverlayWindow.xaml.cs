using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using FocusCurtain.Native;
using WpfColor = System.Windows.Media.Color;

namespace FocusCurtain.Views;

/// <summary>
/// 单个物理显示器对应的全穿透变暗遮罩窗口（支持可选 DWM 背景微模糊）
/// </summary>
public partial class DimOverlayWindow : Window
{
    private double _targetOpacity;
    private bool _isCurrentlyTopmost;
    private bool _isHandleReady;
    private bool _blurEnabled;
    private bool _blurCurrentlyApplied;
    private bool _excludeFromCapture;
    private HwndSource? _hwndSource;
    private readonly SolidColorBrush _surfaceBrush = new(Colors.Black);

    public IntPtr Handle { get; private set; }
    public IntPtr MonitorHandle { get; }

    public DimOverlayWindow(IntPtr monitorHandle)
    {
        MonitorHandle = monitorHandle;
        InitializeComponent();
        DimSurface.Background = _surfaceBrush;
    }

    /// <summary>
    /// 初始化窗口句柄（以完全透明状态 Show，避免闪屏）
    /// </summary>
    public void EnsureCreated()
    {
        if (!_isHandleReady)
        {
            Show();
        }
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        var helper = new WindowInteropHelper(this);
        Handle = helper.Handle;

        // 设置穿透、无焦点、隐藏任务栏/Alt+Tab 扩展样式
        long exStyle = NativeMethods.GetWindowLongPtr(Handle, NativeConstants.GWL_EXSTYLE);
        exStyle |= NativeConstants.WS_EX_LAYERED
                 | NativeConstants.WS_EX_TRANSPARENT
                 | NativeConstants.WS_EX_TOOLWINDOW
                 | NativeConstants.WS_EX_NOACTIVATE;
        NativeMethods.SetWindowLongPtr(Handle, NativeConstants.GWL_EXSTYLE, exStyle);

        _hwndSource = HwndSource.FromHwnd(Handle);
        _hwndSource?.AddHook(WndProc);

        _isHandleReady = true;
        UpdateBlurComposition();
        ApplyDisplayAffinity();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        switch (msg)
        {
            case NativeConstants.WM_MOUSEACTIVATE:
                handled = true;
                return new IntPtr(NativeConstants.MA_NOACTIVATE);

            case NativeConstants.WM_NCHITTEST:
                handled = true;
                return new IntPtr(NativeConstants.HTTRANSPARENT);
        }

        return IntPtr.Zero;
    }

    /// <summary>
    /// 更新遮罩颜色
    /// </summary>
    public void SetColor(WpfColor color)
    {
        _surfaceBrush.Color = WpfColor.FromRgb(color.R, color.G, color.B);
    }

    /// <summary>
    /// 启用或关闭 DWM 背景微模糊效果
    /// </summary>
    public void SetBackgroundBlur(bool enabled)
    {
        if (_blurEnabled == enabled)
            return;

        _blurEnabled = enabled;
        UpdateBlurComposition();
    }

    /// <summary>
    /// 设置是否在截屏 / 录屏（OBS、腾讯会议、Teams 等）中隐藏本遮罩（Windows 10 2004+）
    /// </summary>
    public void SetExcludeFromCapture(bool exclude)
    {
        if (_excludeFromCapture == exclude)
            return;

        _excludeFromCapture = exclude;
        ApplyDisplayAffinity();
    }

    private void ApplyDisplayAffinity()
    {
        if (Handle == IntPtr.Zero) return;
        NativeMethods.SetWindowDisplayAffinity(
            Handle,
            _excludeFromCapture ? NativeConstants.WDA_EXCLUDEFROMCAPTURE : NativeConstants.WDA_NONE);
    }

    /// <summary>
    /// 使用物理像素坐标精确定位遮罩并插入到指定 Z-Order 之后
    /// </summary>
    internal void PlaceAt(RECT physicalBounds, IntPtr insertAfterHwnd, bool targetIsTopmost)
    {
        if (Handle == IntPtr.Zero || physicalBounds.IsEmpty)
            return;

        // 防止遮罩从 Topmost 层级降回普通层级时卡在 Topmost 队列中
        if (!targetIsTopmost && _isCurrentlyTopmost)
        {
            NativeMethods.SetWindowPos(
                Handle,
                NativeConstants.HWND_NOTOPMOST,
                0, 0, 0, 0,
                NativeConstants.SWP_NOMOVE | NativeConstants.SWP_NOSIZE | NativeConstants.SWP_NOACTIVATE);
            _isCurrentlyTopmost = false;
        }

        uint flags = NativeConstants.SWP_NOACTIVATE | NativeConstants.SWP_NOSENDCHANGING;
        NativeMethods.SetWindowPos(
            Handle,
            insertAfterHwnd,
            physicalBounds.Left,
            physicalBounds.Top,
            physicalBounds.Width,
            physicalBounds.Height,
            flags);

        // 检查最终是否处于 Topmost 队列
        long exStyle = NativeMethods.GetWindowLongPtr(Handle, NativeConstants.GWL_EXSTYLE);
        _isCurrentlyTopmost = (exStyle & NativeConstants.WS_EX_TOPMOST) != 0;
    }

    /// <summary>
    /// 平滑淡入/淡出至目标透明度（150ms~200ms 丝滑过渡）
    /// </summary>
    public void FadeTo(double targetOpacity, int durationMs = 180)
    {
        targetOpacity = Math.Clamp(targetOpacity, 0.0, 0.95);

        if (Math.Abs(_targetOpacity - targetOpacity) < 0.001)
            return;

        _targetOpacity = targetOpacity;

        // 淡入时先开启背景微模糊；淡出到 0 时在动画结束或立即关闭模糊，避免透明状态残留模糊层
        if (_targetOpacity > 0.001)
        {
            UpdateBlurComposition();
        }

        if (durationMs <= 0)
        {
            DimSurface.BeginAnimation(OpacityProperty, null);
            DimSurface.Opacity = targetOpacity;
            UpdateBlurComposition();
            return;
        }

        var animation = new DoubleAnimation
        {
            To = targetOpacity,
            Duration = TimeSpan.FromMilliseconds(durationMs),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };

        if (targetOpacity <= 0.001)
        {
            animation.Completed += (_, _) =>
            {
                if (_targetOpacity <= 0.001)
                {
                    UpdateBlurComposition();
                }
            };
        }

        DimSurface.BeginAnimation(OpacityProperty, animation, HandoffBehavior.SnapshotAndReplace);
    }

    private void UpdateBlurComposition()
    {
        if (Handle == IntPtr.Zero)
            return;

        bool shouldApplyBlur = _blurEnabled && _targetOpacity > 0.001;
        if (shouldApplyBlur == _blurCurrentlyApplied)
            return;

        ApplyAccentPolicy(shouldApplyBlur ? AccentState.ACCENT_ENABLE_BLURBEHIND : AccentState.ACCENT_DISABLED);
        _blurCurrentlyApplied = shouldApplyBlur;
    }

    private void ApplyAccentPolicy(AccentState state)
    {
        var accent = new AccentPolicy
        {
            AccentState = state,
            AccentFlags = 0,
            GradientColor = 0,
            AnimationId = 0
        };

        int size = Marshal.SizeOf(accent);
        IntPtr ptr = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.StructureToPtr(accent, ptr, fDeleteOld: false);
            var data = new WindowCompositionAttributeData
            {
                Attribute = WindowCompositionAttribute.WCA_ACCENT_POLICY,
                SizeOfData = size,
                Data = ptr
            };

            NativeMethods.SetWindowCompositionAttribute(Handle, ref data);
        }
        finally
        {
            Marshal.FreeHGlobal(ptr);
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        if (_blurCurrentlyApplied && Handle != IntPtr.Zero)
        {
            ApplyAccentPolicy(AccentState.ACCENT_DISABLED);
            _blurCurrentlyApplied = false;
        }

        _hwndSource?.RemoveHook(WndProc);
        _hwndSource = null;
        base.OnClosed(e);
    }
}
