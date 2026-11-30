using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using FocusCurtain.Core;
using FocusCurtain.Models;
using FocusCurtain.Services;
using WpfBrush = System.Windows.Media.Brush;
using WpfBrushes = System.Windows.Media.Brushes;
using WpfButton = System.Windows.Controls.Button;

namespace FocusCurtain.Views;

/// <summary>
/// 无边框双主题进阶设置窗口（3 页胶囊导航 + 可视化主题预览卡片 + 可爱圆角键帽录制 + 白名单）
/// </summary>
public partial class SettingsWindow : Window
{
    private enum HotkeyRecordTarget
    {
        None,
        Toggle,
        Peek,
        Pin,
        ScrollModifiers
    }

    private readonly DimmingEngine _engine;
    private readonly SettingsService _settingsService;
    private readonly StartupService _startupService;
    private readonly InputHookManager? _inputHookManager;

    private bool _isSyncing;
    private HotkeyRecordTarget _recordTarget = HotkeyRecordTarget.None;
    private HotkeyBinding? _pendingScrollModifiers;

    internal SettingsWindow(
        DimmingEngine engine,
        SettingsService settingsService,
        StartupService startupService,
        InputHookManager? inputHookManager = null)
    {
        _engine = engine;
        _settingsService = settingsService;
        _startupService = startupService;
        _inputHookManager = inputHookManager;

        InitializeComponent();
        PreviewKeyDown += SettingsWindow_PreviewKeyDown;
        PreviewKeyUp += SettingsWindow_PreviewKeyUp;
        LocalizationService.LanguageChanged += OnLanguageChanged;
        ThemeManager.ThemeChanged += OnThemeChanged;
        SyncFromSettings();
    }

    private void OnLanguageChanged(object? sender, EventArgs e) => RefreshLocalizedText();

    private void OnThemeChanged(object? sender, AppTheme theme)
    {
        UpdateThemeCardSelection();
        RefreshHotkeyButtons();
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left)
        {
            DragMove();
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void NavTab_Checked(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;

        GeneralPage.Visibility = TabGeneralRadio.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        HotkeysPage.Visibility = TabHotkeysRadio.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        WhitelistPage.Visibility = TabWhitelistRadio.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;

        if (_recordTarget != HotkeyRecordTarget.None && TabHotkeysRadio.IsChecked != true)
        {
            StopRecording();
        }
    }

    public void SyncFromSettings()
    {
        _isSyncing = true;
        try
        {
            LanguageCombo.SelectedIndex = _engine.Settings.Language switch
            {
                AppLanguage.Auto => 0,
                AppLanguage.ZhCn => 1,
                AppLanguage.EnUs => 2,
                _ => 0
            };

            FadeSpeedCombo.SelectedIndex = _engine.Settings.FadeDurationMs switch
            {
                <= 130 => 0,
                >= 240 => 2,
                _ => 1
            };

            DimStepCombo.SelectedIndex = _engine.Settings.DimStepPercent >= 8 ? 1 : 0;

            AutoStartToggle.IsChecked = _startupService.IsAutoStartEnabled();
            FullscreenPauseToggle.IsChecked = _engine.Settings.EnableFullscreenPause;
            HideCaptureToggle.IsChecked = _engine.Settings.HideFromScreenCapture;
            DimTaskbarToggle.IsChecked = _engine.Settings.DimTaskbar;
            FollowThemeToggle.IsChecked = _engine.Settings.FollowSystemTheme;
            UpdateThemeCardSelection();
            RefreshWhitelist();
            RefreshLocalizedText();
        }
        finally
        {
            _isSyncing = false;
        }
    }

    private void RefreshLocalizedText()
    {
        ConfigPathText.Text = LocalizationService.Format("Str_ConfigPathFmt", _settingsService.SettingsFilePath);
        RefreshThemeSummary();
        RefreshHotkeyButtons();
    }

    private bool IsAlwaysBrightTabActive => WhitelistBrightRadio?.IsChecked == true;

    private void WhitelistRuleTab_Checked(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        RefreshWhitelist();
    }

    private void RefreshWhitelist()
    {
        bool alwaysBright = IsAlwaysBrightTabActive;
        List<string> source = alwaysBright
            ? _engine.Settings.AlwaysBrightProcesses
            : _engine.Settings.ExcludedProcesses;

        var items = source
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
            .ToList();

        WhitelistDescText.Text = LocalizationService.Get(alwaysBright ? "Str_AlwaysBrightDesc" : "Str_WhitelistDesc");
        WhitelistPlaceholderText.Text = LocalizationService.Get(alwaysBright ? "Str_AlwaysBrightPlaceholder" : "Str_WhitelistPlaceholder");
        EmptyWhitelistHint.Text = LocalizationService.Get(alwaysBright ? "Str_AlwaysBrightEmpty" : "Str_WhitelistEmpty");

        WhitelistListBox.ItemsSource = items;
        EmptyWhitelistHint.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void RefreshThemeSummary()
    {
        string modeLabel = LocalizationService.Get(_engine.IsSystemLightTheme ? "Str_ThemeDay" : "Str_ThemeNight");
        int dayPct = (int)Math.Round(_engine.Settings.DayPreset.DimOpacity * 100);
        int nightPct = (int)Math.Round(_engine.Settings.NightPreset.DimOpacity * 100);
        ThemePresetSummaryText.Text = LocalizationService.Format(
            "Str_ThemeSummaryFmt",
            modeLabel,
            dayPct,
            _engine.Settings.DayPreset.DimColorHex,
            nightPct,
            _engine.Settings.NightPreset.DimColorHex);
    }

    private void RefreshHotkeyButtons()
    {
        ToggleHotkeyButton.Content = _recordTarget == HotkeyRecordTarget.Toggle
            ? BuildRecordingHint(LocalizationService.Get("Str_RecordKeyPrompt"))
            : BuildKeycapPanel(_engine.Settings.ToggleHotkey);

        PeekHotkeyButton.Content = _recordTarget == HotkeyRecordTarget.Peek
            ? BuildRecordingHint(LocalizationService.Get("Str_RecordKeyPrompt"))
            : BuildKeycapPanel(_engine.Settings.PeekHotkey);

        PinHotkeyButton.Content = _recordTarget == HotkeyRecordTarget.Pin
            ? BuildRecordingHint(LocalizationService.Get("Str_RecordKeyPrompt"))
            : BuildKeycapPanel(_engine.Settings.PinHotkey);

        ScrollModifierButton.Content = _recordTarget == HotkeyRecordTarget.ScrollModifiers
            ? (_pendingScrollModifiers?.HasAnyModifier == true
                ? BuildKeycapPanel(_pendingScrollModifiers, LocalizationService.Get("Str_ReleaseToConfirm"))
                : BuildRecordingHint(LocalizationService.Get("Str_RecordModPrompt")))
            : BuildKeycapPanel(_engine.Settings.ScrollDimModifiers, LocalizationService.Get("Str_WheelGesture"));
    }

    private UIElement BuildRecordingHint(string prompt)
    {
        return new TextBlock
        {
            Text = prompt,
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = (WpfBrush)FindResource("TextPrimaryBrush")
        };
    }

    /// <summary>
    /// 将快捷键渲染为可爱的圆角小键帽组合（如 [Ctrl] + [Alt] + [D]）
    /// </summary>
    private UIElement BuildKeycapPanel(HotkeyBinding binding, string? suffix = null)
    {
        var keys = new List<string>();
        if (binding.Ctrl) keys.Add("Ctrl");
        if (binding.Alt) keys.Add("Alt");
        if (binding.Shift) keys.Add("Shift");
        if (binding.Win) keys.Add("Win");
        if (binding.VirtualKey > 0) keys.Add(HotkeyBinding.FormatVirtualKey(binding.VirtualKey));
        if (!string.IsNullOrEmpty(suffix)) keys.Add(suffix);

        var panel = new StackPanel
        {
            Orientation = System.Windows.Controls.Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center
        };

        WpfBrush capBg = (WpfBrush)FindResource("BgCardBrush");
        WpfBrush capBorder = (WpfBrush)FindResource("BorderSoftBrush");
        WpfBrush textPrimary = (WpfBrush)FindResource("TextPrimaryBrush");
        WpfBrush textSecondary = (WpfBrush)FindResource("TextSecondaryBrush");

        for (int i = 0; i < keys.Count; i++)
        {
            if (i > 0)
            {
                panel.Children.Add(new TextBlock
                {
                    Text = "+",
                    FontSize = 11,
                    Foreground = textSecondary,
                    Margin = new Thickness(4, 0, 4, 0),
                    VerticalAlignment = VerticalAlignment.Center
                });
            }

            var cap = new Border
            {
                CornerRadius = new CornerRadius(7),
                Background = capBg,
                BorderBrush = capBorder,
                BorderThickness = new Thickness(1, 1, 1, 2),
                Padding = new Thickness(7, 2, 7, 2),
                Child = new TextBlock
                {
                    Text = keys[i],
                    FontFamily = new System.Windows.Media.FontFamily("Consolas, Microsoft YaHei UI"),
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = textPrimary
                }
            };
            panel.Children.Add(cap);
        }

        return panel;
    }

    private void UpdateThemeCardSelection()
    {
        WpfBrush activeBorder = (WpfBrush)FindResource("AccentWarmBrush");
        WpfBrush activeBg = (WpfBrush)FindResource("AccentSoftFillBrush");
        WpfBrush normalBg = (WpfBrush)FindResource("BgSectionBrush");

        bool isCream = _engine.Settings.UiTheme == AppTheme.Cream;

        ThemeCreamCard.BorderBrush = isCream ? activeBorder : WpfBrushes.Transparent;
        ThemeCreamCard.Background = isCream ? activeBg : normalBg;

        ThemeClassicCard.BorderBrush = !isCream ? activeBorder : WpfBrushes.Transparent;
        ThemeClassicCard.Background = !isCream ? activeBg : normalBg;
    }

    private void ThemeCreamCard_Click(object sender, MouseButtonEventArgs e) => SwitchUiTheme(AppTheme.Cream);
    private void ThemeClassicCard_Click(object sender, MouseButtonEventArgs e) => SwitchUiTheme(AppTheme.Classic);

    private void SwitchUiTheme(AppTheme theme)
    {
        if (_engine.Settings.UiTheme == theme)
            return;

        _engine.Settings.UiTheme = theme;
        _settingsService.Save(_engine.Settings);
        ThemeManager.ApplyTheme(theme);
        UpdateThemeCardSelection();
    }

    private void LanguageCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isSyncing) return;

        AppLanguage lang = LanguageCombo.SelectedIndex switch
        {
            0 => AppLanguage.Auto,
            1 => AppLanguage.ZhCn,
            2 => AppLanguage.EnUs,
            _ => AppLanguage.Auto
        };

        _engine.Settings.Language = lang;
        _settingsService.Save(_engine.Settings);
        LocalizationService.ApplyLanguage(lang);
    }

    private void FadeSpeedCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isSyncing) return;

        _engine.Settings.FadeDurationMs = FadeSpeedCombo.SelectedIndex switch
        {
            0 => 100,
            2 => 280,
            _ => 180
        };

        _settingsService.Save(_engine.Settings);
    }

    private void DimStepCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isSyncing) return;

        _engine.Settings.DimStepPercent = DimStepCombo.SelectedIndex == 1 ? 10 : 5;
        _settingsService.Save(_engine.Settings);
    }

    private void BeginRecording(HotkeyRecordTarget target)
    {
        _recordTarget = target;
        _pendingScrollModifiers = null;
        if (_inputHookManager != null)
        {
            _inputHookManager.IsSuspended = true;
        }
        RefreshHotkeyButtons();
    }

    private void StopRecording()
    {
        _recordTarget = HotkeyRecordTarget.None;
        _pendingScrollModifiers = null;
        if (_inputHookManager != null)
        {
            _inputHookManager.IsSuspended = false;
        }
        RefreshHotkeyButtons();
    }

    private void RecordToggleHotkey_Click(object sender, RoutedEventArgs e) => BeginRecording(HotkeyRecordTarget.Toggle);
    private void RecordPeekHotkey_Click(object sender, RoutedEventArgs e) => BeginRecording(HotkeyRecordTarget.Peek);
    private void RecordPinHotkey_Click(object sender, RoutedEventArgs e) => BeginRecording(HotkeyRecordTarget.Pin);
    private void RecordScrollModifiers_Click(object sender, RoutedEventArgs e) => BeginRecording(HotkeyRecordTarget.ScrollModifiers);

    private void ResetHotkeysButton_Click(object sender, RoutedEventArgs e)
    {
        StopRecording();
        _engine.Settings.ToggleHotkey = HotkeyBinding.DefaultToggle();
        _engine.Settings.PeekHotkey = HotkeyBinding.DefaultPeek();
        _engine.Settings.PinHotkey = HotkeyBinding.DefaultPin();
        _engine.Settings.ScrollDimModifiers = HotkeyBinding.DefaultScrollModifiers();
        _settingsService.Save(_engine.Settings);
        RefreshHotkeyButtons();
    }

    private void SettingsWindow_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (_recordTarget == HotkeyRecordTarget.None)
            return;

        e.Handled = true;

        Key key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key == Key.Escape)
        {
            StopRecording();
            return;
        }

        ModifierKeys mods = Keyboard.Modifiers;
        bool ctrl = mods.HasFlag(ModifierKeys.Control);
        bool alt = mods.HasFlag(ModifierKeys.Alt);
        bool shift = mods.HasFlag(ModifierKeys.Shift);
        bool win = mods.HasFlag(ModifierKeys.Windows)
                || Keyboard.IsKeyDown(Key.LWin)
                || Keyboard.IsKeyDown(Key.RWin);

        int vk = KeyInterop.VirtualKeyFromKey(key);

        if (_recordTarget == HotkeyRecordTarget.ScrollModifiers)
        {
            if (ctrl || alt || shift || win)
            {
                _pendingScrollModifiers = new HotkeyBinding
                {
                    Ctrl = ctrl,
                    Alt = alt,
                    Shift = shift,
                    Win = win,
                    VirtualKey = 0
                };
                RefreshHotkeyButtons();
            }
            return;
        }

        if (HotkeyBinding.IsModifierVirtualKey(vk) || vk == 0)
            return;

        if (!(ctrl || alt || shift || win))
            return;

        var binding = new HotkeyBinding
        {
            Ctrl = ctrl,
            Alt = alt,
            Shift = shift,
            Win = win,
            VirtualKey = vk
        };

        if (_recordTarget == HotkeyRecordTarget.Toggle)
        {
            _engine.Settings.ToggleHotkey = binding;
        }
        else if (_recordTarget == HotkeyRecordTarget.Peek)
        {
            _engine.Settings.PeekHotkey = binding;
        }
        else if (_recordTarget == HotkeyRecordTarget.Pin)
        {
            _engine.Settings.PinHotkey = binding;
        }

        _settingsService.Save(_engine.Settings);
        StopRecording();
    }

    private void SettingsWindow_PreviewKeyUp(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (_recordTarget != HotkeyRecordTarget.ScrollModifiers)
            return;

        if (_pendingScrollModifiers?.HasAnyModifier == true)
        {
            e.Handled = true;
            _engine.Settings.ScrollDimModifiers = _pendingScrollModifiers;
            _settingsService.Save(_engine.Settings);
            StopRecording();
        }
    }

    private void AutoStartToggle_Click(object sender, RoutedEventArgs e)
    {
        if (_isSyncing) return;
        bool enable = AutoStartToggle.IsChecked == true;
        if (!_startupService.SetAutoStart(enable))
        {
            AutoStartToggle.IsChecked = _startupService.IsAutoStartEnabled();
        }
    }

    private void FullscreenPauseToggle_Click(object sender, RoutedEventArgs e)
    {
        if (_isSyncing) return;
        _engine.Settings.EnableFullscreenPause = FullscreenPauseToggle.IsChecked == true;
        _settingsService.Save(_engine.Settings);
        _engine.RefreshCurrentState();
    }

    private void HideCaptureToggle_Click(object sender, RoutedEventArgs e)
    {
        if (_isSyncing) return;
        _engine.SetExcludeFromCapture(HideCaptureToggle.IsChecked == true);
        _settingsService.Save(_engine.Settings);
    }

    private void DimTaskbarToggle_Click(object sender, RoutedEventArgs e)
    {
        if (_isSyncing) return;
        _engine.SetDimTaskbar(DimTaskbarToggle.IsChecked == true);
        _settingsService.Save(_engine.Settings);
    }

    private void FollowThemeToggle_Click(object sender, RoutedEventArgs e)
    {
        if (_isSyncing) return;
        _engine.SetFollowSystemTheme(FollowThemeToggle.IsChecked == true);
        _settingsService.Save(_engine.Settings);
        RefreshThemeSummary();
    }

    private void AddProcessButton_Click(object sender, RoutedEventArgs e) => TryAddManualProcess();

    private void AddProcessInput_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (_recordTarget != HotkeyRecordTarget.None) return;
        if (e.Key == Key.Enter)
        {
            TryAddManualProcess();
        }
    }

    private void TryAddManualProcess()
    {
        string raw = AddProcessInput.Text.Trim();
        if (string.IsNullOrEmpty(raw)) return;

        bool added = IsAlwaysBrightTabActive
            ? _engine.AddAlwaysBrightProcess(raw)
            : _engine.AddExcludedProcess(raw);

        if (added)
        {
            _settingsService.Save(_engine.Settings);
            RefreshWhitelist();
        }

        AddProcessInput.Text = string.Empty;
    }

    private void RemoveProcessButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is WpfButton btn && btn.Tag is string processName)
        {
            bool removed = IsAlwaysBrightTabActive
                ? _engine.RemoveAlwaysBrightProcess(processName)
                : _engine.RemoveExcludedProcess(processName);

            if (removed)
            {
                _settingsService.Save(_engine.Settings);
                RefreshWhitelist();
            }
        }
    }

    private void ExportConfigButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Filter = "JSON Config (*.json)|*.json",
            FileName = "Halo-settings.json",
            DefaultExt = ".json"
        };

        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            _settingsService.ExportTo(dialog.FileName, _engine.Settings);
            System.Windows.MessageBox.Show(
                this,
                LocalizationService.Format("Str_ExportSuccess", dialog.FileName),
                LocalizationService.Get("Str_DialogTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(
                this,
                LocalizationService.Format("Str_ExportFailed", ex.Message),
                LocalizationService.Get("Str_DialogTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void ImportConfigButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "JSON Config (*.json)|*.json",
            DefaultExt = ".json"
        };

        if (dialog.ShowDialog(this) != true)
            return;

        AppSettings? imported = _settingsService.ImportFrom(dialog.FileName);
        if (imported == null)
        {
            System.Windows.MessageBox.Show(
                this,
                LocalizationService.Get("Str_ImportFailed"),
                LocalizationService.Get("Str_DialogTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        StopRecording();
        _engine.ApplySettings(imported);
        _settingsService.Save(_engine.Settings);
        LocalizationService.ApplyLanguage(_engine.Settings.Language);
        ThemeManager.ApplyTheme(_engine.Settings.UiTheme);
        SyncFromSettings();

        System.Windows.MessageBox.Show(
            this,
            LocalizationService.Get("Str_ImportSuccess"),
            LocalizationService.Get("Str_DialogTitle"),
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private void ResetAllSettingsButton_Click(object sender, RoutedEventArgs e)
    {
        StopRecording();
        MessageBoxResult confirm = System.Windows.MessageBox.Show(
            this,
            LocalizationService.Get("Str_ResetConfirmMsg"),
            LocalizationService.Get("Str_ResetConfirmTitle"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes)
            return;

        _engine.ResetToDefaults();
        _settingsService.Save(_engine.Settings);
        LocalizationService.ApplyLanguage(_engine.Settings.Language);
        ThemeManager.ApplyTheme(_engine.Settings.UiTheme);
        SyncFromSettings();
    }

    protected override void OnClosed(EventArgs e)
    {
        LocalizationService.LanguageChanged -= OnLanguageChanged;
        ThemeManager.ThemeChanged -= OnThemeChanged;
        StopRecording();
        base.OnClosed(e);
    }
}
