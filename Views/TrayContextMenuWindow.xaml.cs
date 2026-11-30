using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using FocusCurtain.Core;
using FocusCurtain.Services;
using Forms = System.Windows.Forms;

namespace FocusCurtain.Views;

/// <summary>
/// 奶油/经典双主题自定义 WPF 托盘右键菜单（替代系统默认直角灰白菜单）
/// </summary>
public partial class TrayContextMenuWindow : Window
{
    private readonly DimmingEngine _engine;
    private readonly SettingsService _settingsService;
    private readonly StartupService _startupService;
    private readonly Action _openSettingsAction;
    private readonly Action _exitAction;

    private string? _pendingIgnoreProcess;

    internal TrayContextMenuWindow(
        DimmingEngine engine,
        SettingsService settingsService,
        StartupService startupService,
        Action openSettingsAction,
        Action exitAction)
    {
        _engine = engine;
        _settingsService = settingsService;
        _startupService = startupService;
        _openSettingsAction = openSettingsAction;
        _exitAction = exitAction;

        InitializeComponent();
    }

    public void ShowAtCursor()
    {
        SyncMenuState();
        UpdateLayout();
        PositionNearCursor();

        MenuCard.Opacity = 0;
        Show();
        Activate();

        var fade = new DoubleAnimation
        {
            From = 0,
            To = 1,
            Duration = TimeSpan.FromMilliseconds(120),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        MenuCard.BeginAnimation(OpacityProperty, fade, HandoffBehavior.SnapshotAndReplace);
    }

    private void SyncMenuState()
    {
        bool enabled = _engine.Settings.IsEnabled;
        ToggleText.Text = LocalizationService.Get(enabled ? "Str_TrayTurnOff" : "Str_TrayTurnOn");
        ToggleDot.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;

        string? recent = _engine.LastActiveProcessName;
        if (string.IsNullOrWhiteSpace(recent))
        {
            _pendingIgnoreProcess = null;
            IgnoreRecentText.Text = LocalizationService.Get("Str_TrayIgnoreNone");
            IgnoreRecentBtn.IsEnabled = false;
        }
        else if (_engine.IsProcessExcluded(recent))
        {
            _pendingIgnoreProcess = null;
            IgnoreRecentText.Text = LocalizationService.Format("Str_TrayIgnoredFmt", recent);
            IgnoreRecentBtn.IsEnabled = false;
        }
        else
        {
            _pendingIgnoreProcess = recent;
            IgnoreRecentText.Text = LocalizationService.Format("Str_TrayIgnoreRecentFmt", recent);
            IgnoreRecentBtn.IsEnabled = true;
        }

        AutoStartCheck.Visibility = _startupService.IsAutoStartEnabled()
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void PositionNearCursor()
    {
        System.Drawing.Point cursorPx = Forms.Cursor.Position;
        Forms.Screen screen = Forms.Screen.FromPoint(cursorPx);
        System.Drawing.Rectangle workPx = screen.WorkingArea;

        DpiScale dpi = VisualTreeHelper.GetDpi(this);
        double scaleX = dpi.DpiScaleX > 0 ? dpi.DpiScaleX : 1.0;
        double scaleY = dpi.DpiScaleY > 0 ? dpi.DpiScaleY : 1.0;

        double curX = cursorPx.X / scaleX;
        double curY = cursorPx.Y / scaleY;
        double workLeft = workPx.Left / scaleX;
        double workTop = workPx.Top / scaleY;
        double workRight = workPx.Right / scaleX;
        double workBottom = workPx.Bottom / scaleY;

        double w = ActualWidth > 0 ? ActualWidth : Width;
        double h = ActualHeight > 0 ? ActualHeight : 230;

        double targetLeft = curX - w + 16;
        double targetTop = curY - h + 8;

        Left = Math.Clamp(targetLeft, workLeft - 6, Math.Max(workLeft - 6, workRight - w + 6));
        Top = Math.Clamp(targetTop, workTop - 6, Math.Max(workTop - 6, workBottom - h + 6));
    }

    private void Window_Deactivated(object? sender, EventArgs e)
    {
        if (IsVisible)
        {
            Hide();
        }
    }

    private void ToggleBtn_Click(object sender, RoutedEventArgs e)
    {
        Hide();
        _engine.SetEnabled(!_engine.Settings.IsEnabled);
        _settingsService.Save(_engine.Settings);
    }

    private void IgnoreRecentBtn_Click(object sender, RoutedEventArgs e)
    {
        Hide();
        if (!string.IsNullOrEmpty(_pendingIgnoreProcess))
        {
            if (_engine.AddExcludedProcess(_pendingIgnoreProcess))
            {
                _settingsService.Save(_engine.Settings);
            }
        }
    }

    private void SettingsBtn_Click(object sender, RoutedEventArgs e)
    {
        Hide();
        _openSettingsAction();
    }

    private void AutoStartBtn_Click(object sender, RoutedEventArgs e)
    {
        Hide();
        bool next = !_startupService.IsAutoStartEnabled();
        _startupService.SetAutoStart(next);
    }

    private void ExitBtn_Click(object sender, RoutedEventArgs e)
    {
        Hide();
        _exitAction();
    }
}
