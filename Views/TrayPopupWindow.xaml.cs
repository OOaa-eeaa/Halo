using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using FocusCurtain.Core;
using FocusCurtain.Models;
using FocusCurtain.Services;
using Forms = System.Windows.Forms;
using WpfBrush = System.Windows.Media.Brush;
using WpfBrushes = System.Windows.Media.Brushes;
using WpfButton = System.Windows.Controls.Button;
using WpfColor = System.Windows.Media.Color;
using WpfColorConverter = System.Windows.Media.ColorConverter;

namespace FocusCurtain.Views;

/// <summary>
/// 托盘左键弹出的主控制卡片（支持 奶油光屿 / 经典极简 双主题热切换 + 180ms 悬浮淡入动效）
/// </summary>
public partial class TrayPopupWindow : Window
{
    private readonly DimmingEngine _engine;
    private readonly SettingsService _settingsService;
    private readonly Action _openSettingsAction;

    private bool _isSyncingUi;
    private bool _suppressDeactivateHide;
    private bool _isClosingAnimRunning;
    private DateTime _lastHiddenUtc = DateTime.MinValue;
    private Storyboard? _breathingGlow;

    internal TrayPopupWindow(
        DimmingEngine engine,
        SettingsService settingsService,
        Action openSettingsAction)
    {
        _engine = engine;
        _settingsService = settingsService;
        _openSettingsAction = openSettingsAction;

        InitializeComponent();
        _breathingGlow = (Storyboard)FindResource("BreathingGlowStoryboard");
        ThemeManager.ThemeChanged += OnThemeChanged;
        LocalizationService.LanguageChanged += OnLanguageChanged;
        SyncFromSettings();
    }

    private void OnThemeChanged(object? sender, AppTheme theme)
    {
        SyncFromSettings();
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        SyncFromSettings();
    }

    /// <summary>
    /// 切换显示或隐藏托盘控制卡片（180ms 轻微上浮 + 淡入淡出）
    /// </summary>
    public void ToggleNearTaskbar()
    {
        if (IsVisible && !_isClosingAnimRunning)
        {
            AnimateHide();
            return;
        }

        if ((DateTime.UtcNow - _lastHiddenUtc).TotalMilliseconds < 200)
            return;

        SyncFromSettings();
        PositionNearTaskbar();

        _isClosingAnimRunning = false;
        MainCard.Opacity = 0;
        CardTranslate.Y = 10;

        Show();
        Activate();
        PlayShowAnimation();
    }

    private void PlayShowAnimation()
    {
        var fadeIn = new DoubleAnimation
        {
            From = 0,
            To = 1,
            Duration = TimeSpan.FromMilliseconds(180),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };

        var slideUp = new DoubleAnimation
        {
            From = 10,
            To = 0,
            Duration = TimeSpan.FromMilliseconds(180),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };

        MainCard.BeginAnimation(OpacityProperty, fadeIn, HandoffBehavior.SnapshotAndReplace);
        CardTranslate.BeginAnimation(TranslateTransform.YProperty, slideUp, HandoffBehavior.SnapshotAndReplace);
    }

    private void AnimateHide()
    {
        if (!IsVisible || _isClosingAnimRunning)
            return;

        _isClosingAnimRunning = true;
        _lastHiddenUtc = DateTime.UtcNow;

        var fadeOut = new DoubleAnimation
        {
            To = 0,
            Duration = TimeSpan.FromMilliseconds(140),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
        };

        var slideDown = new DoubleAnimation
        {
            To = 8,
            Duration = TimeSpan.FromMilliseconds(140),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
        };

        fadeOut.Completed += (_, _) =>
        {
            if (_isClosingAnimRunning)
            {
                _isClosingAnimRunning = false;
                Hide();
            }
        };

        MainCard.BeginAnimation(OpacityProperty, fadeOut, HandoffBehavior.SnapshotAndReplace);
        CardTranslate.BeginAnimation(TranslateTransform.YProperty, slideDown, HandoffBehavior.SnapshotAndReplace);
    }

    public void SyncFromSettings()
    {
        _isSyncingUi = true;
        try
        {
            AppSettings s = _engine.Settings;

            MasterToggle.IsChecked = s.IsEnabled;
            UpdateStatusHeader(s.IsEnabled);

            int percent = (int)Math.Round(s.DimOpacity * 100);
            OpacitySlider.Value = percent;
            OpacityPercentText.Text = $"{percent}%";

            SingleWindowRadio.IsChecked = s.HighlightMode == HighlightMode.SingleWindow;
            DualWindowRadio.IsChecked = s.HighlightMode == HighlightMode.KeepLastTwoWindows;
            SameAppRadio.IsChecked = s.HighlightMode == HighlightMode.SameApplication;

            MultiMonitorCombo.SelectedIndex = s.MultiMonitorMode switch
            {
                MultiMonitorMode.GlobalFocus => 0,
                MultiMonitorMode.PerMonitorIndependent => 1,
                MultiMonitorMode.PrimaryOnly => 2,
                _ => 0
            };

            BlurToggle.IsChecked = s.EnableBackgroundBlur;
            DragFadeToggle.IsChecked = s.EnableDragAutoFade;

            RebuildCustomColorSwatches();
            UpdatePresetSelection(s.DimColorHex);
        }
        finally
        {
            _isSyncingUi = false;
        }
    }

    private void UpdateStatusHeader(bool isEnabled)
    {
        StatusSubtitleText.Text = LocalizationService.Get(isEnabled ? "Str_StatusLit" : "Str_StatusResting");

        if (_breathingGlow != null)
        {
            if (isEnabled && ThemeManager.CurrentTheme == AppTheme.Cream)
            {
                _breathingGlow.Begin(this, isControllable: true);
            }
            else
            {
                _breathingGlow.Stop(this);
                IconGlow.Opacity = 0;
            }
        }
    }

    private void PositionNearTaskbar()
    {
        UpdateLayout();

        System.Drawing.Point cursorPx = Forms.Cursor.Position;
        Forms.Screen screen = Forms.Screen.FromPoint(cursorPx);
        System.Drawing.Rectangle workPx = screen.WorkingArea;
        System.Drawing.Rectangle boundsPx = screen.Bounds;

        DpiScale dpi = VisualTreeHelper.GetDpi(this);
        double scaleX = dpi.DpiScaleX > 0 ? dpi.DpiScaleX : 1.0;
        double scaleY = dpi.DpiScaleY > 0 ? dpi.DpiScaleY : 1.0;

        double workLeft = workPx.Left / scaleX;
        double workTop = workPx.Top / scaleY;
        double workRight = workPx.Right / scaleX;
        double workBottom = workPx.Bottom / scaleY;

        double popupWidth = ActualWidth > 0 ? ActualWidth : Width;
        double popupHeight = ActualHeight > 0 ? ActualHeight : 440;

        // 主卡片外层有 18px 阴影留白，因此距任务栏净悬浮 12px 对应窗口偏移 -6px
        const double edgeOffset = -6;

        double targetLeft;
        double targetTop;

        if (workPx.Top > boundsPx.Top)
        {
            targetLeft = (cursorPx.X / scaleX) - (popupWidth / 2.0);
            targetTop = workTop + edgeOffset;
        }
        else if (workPx.Left > boundsPx.Left)
        {
            targetLeft = workLeft + edgeOffset;
            targetTop = (cursorPx.Y / scaleY) - (popupHeight / 2.0);
        }
        else if (workPx.Right < boundsPx.Right)
        {
            targetLeft = workRight - popupWidth - edgeOffset;
            targetTop = (cursorPx.Y / scaleY) - (popupHeight / 2.0);
        }
        else
        {
            targetLeft = workRight - popupWidth - edgeOffset;
            targetTop = workBottom - popupHeight - edgeOffset;
        }

        Left = Math.Clamp(targetLeft, workLeft - 12, Math.Max(workLeft - 12, workRight - popupWidth + 12));
        Top = Math.Clamp(targetTop, workTop - 12, Math.Max(workTop - 12, workBottom - popupHeight + 12));
    }

    private void RebuildCustomColorSwatches()
    {
        CustomSwatchesPanel.Children.Clear();

        if (_engine.Settings.CustomColors.Count == 0)
        {
            CustomSwatchesPanel.Visibility = Visibility.Collapsed;
            return;
        }

        CustomSwatchesPanel.Visibility = Visibility.Visible;

        foreach (string hex in _engine.Settings.CustomColors)
        {
            WpfColor color;
            try
            {
                if (WpfColorConverter.ConvertFromString(hex) is WpfColor parsed)
                    color = parsed;
                else
                    continue;
            }
            catch
            {
                continue;
            }

            var ring = new Border
            {
                Width = 26,
                Height = 26,
                CornerRadius = new CornerRadius(13),
                Padding = new Thickness(2),
                Margin = new Thickness(0, 0, 6, 4),
                BorderThickness = new Thickness(2),
                BorderBrush = WpfBrushes.Transparent,
                Cursor = System.Windows.Input.Cursors.Hand,
                Tag = hex,
                ToolTip = LocalizationService.Format("Str_CustomSwatchTipFmt", hex)
            };

            var dot = new Ellipse
            {
                Width = 18,
                Height = 18,
                Fill = new SolidColorBrush(color),
                Stroke = (WpfBrush)FindResource("BorderSoftBrush"),
                StrokeThickness = 1
            };

            ring.Child = dot;

            string capturedHex = hex;
            ring.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                _engine.Settings.CustomColorHex = capturedHex;
                ApplyColor(capturedHex);
            };

            ring.MouseRightButtonUp += (_, e) =>
            {
                e.Handled = true;
                RemoveCustomColor(capturedHex);
            };

            CustomSwatchesPanel.Children.Add(ring);
        }
    }

    private void UpdatePresetSelection(string activeHex)
    {
        WpfBrush activeBorder = (WpfBrush)FindResource("AccentWarmBrush");
        WpfBrush activeFill = (WpfBrush)FindResource("AccentSoftFillBrush");
        WpfBrush normalFill = (WpfBrush)FindResource("BgSectionBrush");

        void SetCardState(WpfButton btn, bool active)
        {
            btn.BorderBrush = active ? activeBorder : WpfBrushes.Transparent;
            btn.Background = active ? activeFill : normalFill;
        }

        bool isBlack = string.Equals(activeHex, AppSettings.PresetBlackHex, StringComparison.OrdinalIgnoreCase);
        bool isAmber = string.Equals(activeHex, AppSettings.PresetWarmAmberHex, StringComparison.OrdinalIgnoreCase);
        bool isBlue = string.Equals(activeHex, AppSettings.PresetNightBlueHex, StringComparison.OrdinalIgnoreCase);
        bool isCustom = !isBlack && !isAmber && !isBlue;

        SetCardState(PresetSleepBtn, isBlack);
        SetCardState(PresetStudyBtn, isAmber);
        SetCardState(PresetNightBtn, isBlue);
        SetCardState(PresetCustomBtn, isCustom);

        foreach (Border item in CustomSwatchesPanel.Children.OfType<Border>())
        {
            if (item.Tag is string hex)
            {
                item.BorderBrush = string.Equals(hex, activeHex, StringComparison.OrdinalIgnoreCase)
                    ? activeBorder
                    : WpfBrushes.Transparent;
            }
        }
    }

    private void RemoveCustomColor(string hex)
    {
        _engine.Settings.CustomColors.RemoveAll(c =>
            string.Equals(c, hex, StringComparison.OrdinalIgnoreCase));

        if (string.Equals(_engine.Settings.DimColorHex, hex, StringComparison.OrdinalIgnoreCase))
        {
            _engine.SetColorHex(AppSettings.PresetBlackHex);
        }

        _settingsService.Save(_engine.Settings);
        RebuildCustomColorSwatches();
        UpdatePresetSelection(_engine.Settings.DimColorHex);
    }

    private void Window_Deactivated(object? sender, EventArgs e)
    {
        if (_suppressDeactivateHide)
            return;

        if (IsVisible)
        {
            AnimateHide();
        }
    }

    private void MasterToggle_Click(object sender, RoutedEventArgs e)
    {
        if (_isSyncingUi) return;
        bool enabled = MasterToggle.IsChecked == true;
        _engine.SetEnabled(enabled);
        _settingsService.Save(_engine.Settings);
        UpdateStatusHeader(enabled);
    }

    private void SettingsButton_Click(object sender, RoutedEventArgs e)
    {
        Hide();
        _openSettingsAction();
    }

    private void OpacitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_isSyncingUi) return;

        int percent = (int)Math.Round(e.NewValue);
        OpacityPercentText.Text = $"{percent}%";
        _engine.SetOpacity(percent / 100.0);
        _settingsService.SaveDebounced(_engine.Settings);
    }

    private void PresetBlack_Click(object sender, RoutedEventArgs e) => ApplyAtmospherePreset(AppSettings.PresetBlackHex, 0.65);
    private void PresetAmber_Click(object sender, RoutedEventArgs e) => ApplyAtmospherePreset(AppSettings.PresetWarmAmberHex, 0.55);
    private void PresetBlue_Click(object sender, RoutedEventArgs e) => ApplyAtmospherePreset(AppSettings.PresetNightBlueHex, 0.60);

    private void ApplyAtmospherePreset(string hex, double defaultOpacity)
    {
        _engine.SetColorHex(hex);
        _engine.SetOpacity(defaultOpacity);
        _settingsService.Save(_engine.Settings);

        _isSyncingUi = true;
        try
        {
            int pct = (int)Math.Round(defaultOpacity * 100);
            OpacitySlider.Value = pct;
            OpacityPercentText.Text = $"{pct}%";
        }
        finally
        {
            _isSyncingUi = false;
        }

        UpdatePresetSelection(_engine.Settings.DimColorHex);
    }

    private void CustomColor_Click(object sender, RoutedEventArgs e)
    {
        _suppressDeactivateHide = true;
        bool confirmed = false;
        try
        {
            string startHex = _engine.Settings.CustomColorHex;
            var dialog = new ColorPickerDialog(startHex, previewHex => _engine.PreviewColorHex(previewHex));
            if (dialog.ShowDialog() == true)
            {
                confirmed = true;
                string picked = dialog.SelectedHex.Trim().ToUpperInvariant();
                _engine.Settings.CustomColorHex = picked;

                bool isBuiltIn = string.Equals(picked, AppSettings.PresetBlackHex, StringComparison.OrdinalIgnoreCase)
                              || string.Equals(picked, AppSettings.PresetWarmAmberHex, StringComparison.OrdinalIgnoreCase)
                              || string.Equals(picked, AppSettings.PresetNightBlueHex, StringComparison.OrdinalIgnoreCase);

                if (!isBuiltIn
                    && !_engine.Settings.CustomColors.Any(c => string.Equals(c, picked, StringComparison.OrdinalIgnoreCase))
                    && _engine.Settings.CustomColors.Count < 8)
                {
                    _engine.Settings.CustomColors.Add(picked);
                }

                RebuildCustomColorSwatches();
                ApplyColor(picked);
            }
        }
        finally
        {
            if (!confirmed)
            {
                _engine.EndColorPreview();
            }

            _suppressDeactivateHide = false;
            if (IsVisible)
            {
                Activate();
            }
        }
    }

    private void ApplyColor(string hex)
    {
        _engine.SetColorHex(hex);
        _settingsService.Save(_engine.Settings);
        UpdatePresetSelection(_engine.Settings.DimColorHex);
    }

    private void HighlightMode_Checked(object sender, RoutedEventArgs e)
    {
        if (_isSyncingUi) return;

        HighlightMode mode = SingleWindowRadio.IsChecked == true
            ? HighlightMode.SingleWindow
            : DualWindowRadio.IsChecked == true
                ? HighlightMode.KeepLastTwoWindows
                : HighlightMode.SameApplication;

        _engine.SetHighlightMode(mode);
        _settingsService.Save(_engine.Settings);
    }

    private void MultiMonitorCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isSyncingUi) return;

        MultiMonitorMode mode = MultiMonitorCombo.SelectedIndex switch
        {
            0 => MultiMonitorMode.GlobalFocus,
            1 => MultiMonitorMode.PerMonitorIndependent,
            2 => MultiMonitorMode.PrimaryOnly,
            _ => MultiMonitorMode.GlobalFocus
        };

        _engine.SetMultiMonitorMode(mode);
        _settingsService.Save(_engine.Settings);
    }

    private void BlurToggle_Click(object sender, RoutedEventArgs e)
    {
        if (_isSyncingUi) return;
        _engine.SetBackgroundBlur(BlurToggle.IsChecked == true);
        _settingsService.Save(_engine.Settings);
    }

    private void DragFadeToggle_Click(object sender, RoutedEventArgs e)
    {
        if (_isSyncingUi) return;
        _engine.Settings.EnableDragAutoFade = DragFadeToggle.IsChecked == true;
        _settingsService.Save(_engine.Settings);
    }

    protected override void OnClosed(EventArgs e)
    {
        ThemeManager.ThemeChanged -= OnThemeChanged;
        LocalizationService.LanguageChanged -= OnLanguageChanged;
        base.OnClosed(e);
    }
}
