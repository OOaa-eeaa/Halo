using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using FocusCurtain.Native;
using FocusCurtain.Services;
using Forms = System.Windows.Forms;

namespace FocusCurtain.Views;

/// <summary>
/// 灵动岛风格 HUD 调光胶囊（当前活动显示器底部居中 60px，150ms 缩放淡入，1 秒无操作自动淡出）
/// </summary>
public partial class HudOverlayWindow : Window
{
    private readonly DispatcherTimer _hideTimer;
    private HwndSource? _hwndSource;
    private bool _isHandleReady;

    public HudOverlayWindow()
    {
        InitializeComponent();

        _hideTimer = new DispatcherTimer(DispatcherPriority.Normal)
        {
            Interval = TimeSpan.FromMilliseconds(1000)
        };
        _hideTimer.Tick += (_, _) =>
        {
            _hideTimer.Stop();
            FadeOut();
        };
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);

        IntPtr handle = new WindowInteropHelper(this).Handle;
        long exStyle = NativeMethods.GetWindowLongPtr(handle, NativeConstants.GWL_EXSTYLE);
        exStyle |= NativeConstants.WS_EX_LAYERED
                 | NativeConstants.WS_EX_TRANSPARENT
                 | NativeConstants.WS_EX_TOOLWINDOW
                 | NativeConstants.WS_EX_NOACTIVATE;
        NativeMethods.SetWindowLongPtr(handle, NativeConstants.GWL_EXSTYLE, exStyle);

        _hwndSource = HwndSource.FromHwnd(handle);
        _hwndSource?.AddHook(WndProc);
        _isHandleReady = true;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeConstants.WM_MOUSEACTIVATE)
        {
            handled = true;
            return new IntPtr(NativeConstants.MA_NOACTIVATE);
        }

        if (msg == NativeConstants.WM_NCHITTEST)
        {
            handled = true;
            return new IntPtr(NativeConstants.HTTRANSPARENT);
        }

        return IntPtr.Zero;
    }

    /// <summary>
    /// 显示当前暗度百分比提示（0 ~ 95）
    /// </summary>
    public void ShowOpacity(int percent)
    {
        percent = Math.Clamp(percent, 0, 95);
        ProgressTrack.Visibility = Visibility.Visible;
        StatusLabelText.Visibility = Visibility.Collapsed;
        ProgressFill.Width = Math.Round((percent / 95.0) * ProgressTrack.Width);
        ValueText.Text = $"{percent}%";

        DisplayAndArmHideTimer();
    }

    /// <summary>
    /// 显示全局开关状态提示
    /// </summary>
    public void ShowToggleStatus(bool enabled)
    {
        ProgressTrack.Visibility = Visibility.Collapsed;
        StatusLabelText.Visibility = Visibility.Visible;
        StatusLabelText.Text = LocalizationService.Get("Str_AppName");
        ValueText.Text = LocalizationService.Get(enabled ? "Str_HudEnabled" : "Str_HudPaused");

        DisplayAndArmHideTimer();
    }

    /// <summary>
    /// 显示钉住 / 取消钉住窗口提示
    /// </summary>
    public void ShowPinStatus(bool isPinned, int totalPinned)
    {
        ProgressTrack.Visibility = Visibility.Collapsed;
        StatusLabelText.Visibility = Visibility.Visible;
        StatusLabelText.Text = LocalizationService.Get(isPinned ? "Str_HudPinned" : "Str_HudUnpinned");
        ValueText.Text = totalPinned > 0 ? $"📌 {totalPinned}" : "—";

        DisplayAndArmHideTimer();
    }

    private void DisplayAndArmHideTimer()
    {
        if (!_isHandleReady || !IsVisible)
        {
            Show();
        }

        UpdateLayout();
        PositionBottomCenterOnActiveMonitor();

        var fadeIn = new DoubleAnimation
        {
            To = 1.0,
            Duration = TimeSpan.FromMilliseconds(150),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        var scaleIn = new DoubleAnimation
        {
            To = 1.0,
            Duration = TimeSpan.FromMilliseconds(150),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };

        HudPill.BeginAnimation(OpacityProperty, fadeIn, HandoffBehavior.SnapshotAndReplace);
        HudScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleIn, HandoffBehavior.SnapshotAndReplace);
        HudScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleIn, HandoffBehavior.SnapshotAndReplace);

        _hideTimer.Stop();
        _hideTimer.Start();
    }

    private void PositionBottomCenterOnActiveMonitor()
    {
        // 定位到当前活动显示器底部居中（距底部 60px）
        System.Drawing.Point cursorPx = Forms.Cursor.Position;
        Forms.Screen screen = Forms.Screen.FromPoint(cursorPx);
        System.Drawing.Rectangle workPx = screen.WorkingArea;

        DpiScale dpi = VisualTreeHelper.GetDpi(this);
        double scaleX = dpi.DpiScaleX > 0 ? dpi.DpiScaleX : 1.0;
        double scaleY = dpi.DpiScaleY > 0 ? dpi.DpiScaleY : 1.0;

        double workLeft = workPx.Left / scaleX;
        double workWidth = workPx.Width / scaleX;
        double workBottom = workPx.Bottom / scaleY;

        double w = ActualWidth > 0 ? ActualWidth : 242;
        double h = ActualHeight > 0 ? ActualHeight : 74;

        Left = workLeft + (workWidth - w) / 2.0;
        // 外层有 16px 投影留白，因此距底部 60px 对应窗口偏移 44px
        Top = workBottom - h - 44;
    }

    private void FadeOut()
    {
        var fadeOut = new DoubleAnimation
        {
            To = 0.0,
            Duration = TimeSpan.FromMilliseconds(220),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
        };
        var scaleOut = new DoubleAnimation
        {
            To = 0.94,
            Duration = TimeSpan.FromMilliseconds(220),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
        };

        HudPill.BeginAnimation(OpacityProperty, fadeOut, HandoffBehavior.SnapshotAndReplace);
        HudScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleOut, HandoffBehavior.SnapshotAndReplace);
        HudScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleOut, HandoffBehavior.SnapshotAndReplace);
    }

    protected override void OnClosed(EventArgs e)
    {
        _hideTimer.Stop();
        _hwndSource?.RemoveHook(WndProc);
        _hwndSource = null;
        base.OnClosed(e);
    }
}
