using System.Windows;
using System.Windows.Threading;
using FocusCurtain.Core;
using FocusCurtain.Models;
using FocusCurtain.Services;
using FocusCurtain.Views;
using Microsoft.Win32;
using WpfApplication = System.Windows.Application;

namespace FocusCurtain;

public partial class App : WpfApplication
{
    private const string SingleInstanceMutexName = "Halo_SingleInstance_Mutex_v1";

    private Mutex? _singleInstanceMutex;
    private SettingsService? _settingsService;
    private StartupService? _startupService;
    private ThemeService? _themeService;
    private DimmingEngine? _dimmingEngine;
    private InputHookManager? _inputHookManager;
    private HudOverlayWindow? _hudOverlay;
    private TrayPopupWindow? _trayPopup;
    private SettingsWindow? _settingsWindow;
    private TrayIconService? _trayIconService;
    private DispatcherTimer? _resumeRecoveryTimer;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstanceMutex = new Mutex(true, SingleInstanceMutexName, out bool isNewInstance);
        if (!isNewInstance)
        {
            Shutdown();
            return;
        }

        _settingsService = new SettingsService();
        _startupService = new StartupService();
        _themeService = new ThemeService();
        AppSettings settings = _settingsService.Load();
        LocalizationService.ApplyLanguage(settings.Language);
        ThemeManager.ApplyTheme(settings.UiTheme);

        _dimmingEngine = new DimmingEngine(settings);
        _dimmingEngine.SetSystemTheme(_themeService.IsSystemLightTheme, applyPresetIfFollowing: true);
        _themeService.SystemThemeChanged += OnSystemThemeChanged;

        _hudOverlay = new HudOverlayWindow();
        _trayPopup = new TrayPopupWindow(_dimmingEngine, _settingsService, OpenSettingsWindow);

        _inputHookManager = new InputHookManager(settings);
        _inputHookManager.ToggleRequested += OnToggleHotkeyRequested;
        _inputHookManager.PinRequested += OnPinHotkeyRequested;
        _inputHookManager.PeekStateChanged += OnPeekStateChanged;
        _inputHookManager.DimStepRequested += OnDimStepRequested;
        _inputHookManager.MouseDragStateChanged += OnMouseDragStateChanged;

        _resumeRecoveryTimer = new DispatcherTimer(DispatcherPriority.Normal)
        {
            Interval = TimeSpan.FromMilliseconds(650)
        };
        _resumeRecoveryTimer.Tick += (_, _) =>
        {
            _resumeRecoveryTimer.Stop();
            _inputHookManager?.ReinstallHooks();
            _dimmingEngine?.RecoverAfterSystemResume();
        };

        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        SystemEvents.SessionSwitch += OnSessionSwitch;

        _trayIconService = new TrayIconService(
            _dimmingEngine,
            _settingsService,
            _startupService,
            () => _trayPopup.ToggleNearTaskbar(),
            OpenSettingsWindow,
            Shutdown);

        _dimmingEngine.Start();
        _inputHookManager.Start();
    }

    private void OnToggleHotkeyRequested()
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (_dimmingEngine == null || _settingsService == null) return;
            bool next = !_dimmingEngine.Settings.IsEnabled;
            _dimmingEngine.SetEnabled(next);
            _settingsService.Save(_dimmingEngine.Settings);
            _hudOverlay?.ShowToggleStatus(next);
            if (_trayPopup?.IsVisible == true)
            {
                _trayPopup.SyncFromSettings();
            }
        });
    }

    private void OnPinHotkeyRequested()
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (_dimmingEngine == null) return;
            var (isPinned, totalPinned) = _dimmingEngine.TogglePinCurrentWindow();
            _hudOverlay?.ShowPinStatus(isPinned, totalPinned);
        });
    }

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume)
        {
            ScheduleSystemRecovery();
        }
    }

    private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        if (e.Reason == SessionSwitchReason.SessionUnlock || e.Reason == SessionSwitchReason.ConsoleConnect)
        {
            ScheduleSystemRecovery();
        }
    }

    private void ScheduleSystemRecovery()
    {
        Dispatcher.BeginInvoke(() =>
        {
            _resumeRecoveryTimer?.Stop();
            _resumeRecoveryTimer?.Start();
        });
    }

    private void OnPeekStateChanged(bool isPeeking)
    {
        Dispatcher.BeginInvoke(() =>
        {
            _dimmingEngine?.SetPeeking(isPeeking);
        });
    }

    private void OnDimStepRequested(int deltaPercent)
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (_dimmingEngine == null || _settingsService == null) return;
            int pct = _dimmingEngine.AdjustOpacityByStep(deltaPercent);
            _settingsService.SaveDebounced(_dimmingEngine.Settings);
            _hudOverlay?.ShowOpacity(pct);
            if (_trayPopup?.IsVisible == true)
            {
                _trayPopup.SyncFromSettings();
            }
        });
    }

    private void OnMouseDragStateChanged(bool isDragging)
    {
        Dispatcher.BeginInvoke(() =>
        {
            _dimmingEngine?.SetMouseDragging(isDragging);
        });
    }

    private void OnSystemThemeChanged(bool isLightTheme)
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (_dimmingEngine == null || _settingsService == null) return;
            _dimmingEngine.SetSystemTheme(isLightTheme, applyPresetIfFollowing: true);
            _settingsService.Save(_dimmingEngine.Settings);
            if (_trayPopup?.IsVisible == true)
            {
                _trayPopup.SyncFromSettings();
            }
            if (_settingsWindow?.IsLoaded == true)
            {
                _settingsWindow.SyncFromSettings();
            }
        });
    }

    private void OpenSettingsWindow()
    {
        if (_dimmingEngine == null || _settingsService == null || _startupService == null)
            return;

        if (_settingsWindow != null && _settingsWindow.IsLoaded)
        {
            _settingsWindow.SyncFromSettings();
            if (_settingsWindow.WindowState == WindowState.Minimized)
            {
                _settingsWindow.WindowState = WindowState.Normal;
            }
            _settingsWindow.Activate();
            return;
        }

        _settingsWindow = new SettingsWindow(_dimmingEngine, _settingsService, _startupService, _inputHookManager);
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
        _settingsWindow.Activate();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_dimmingEngine != null && _settingsService != null)
        {
            _settingsService.Save(_dimmingEngine.Settings);
        }
        _settingsService?.Dispose();
        _settingsService = null;

        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        _resumeRecoveryTimer?.Stop();
        _resumeRecoveryTimer = null;

        if (_inputHookManager != null)
        {
            _inputHookManager.ToggleRequested -= OnToggleHotkeyRequested;
            _inputHookManager.PinRequested -= OnPinHotkeyRequested;
            _inputHookManager.PeekStateChanged -= OnPeekStateChanged;
            _inputHookManager.DimStepRequested -= OnDimStepRequested;
            _inputHookManager.MouseDragStateChanged -= OnMouseDragStateChanged;
            _inputHookManager.Dispose();
            _inputHookManager = null;
        }

        if (_themeService != null)
        {
            _themeService.SystemThemeChanged -= OnSystemThemeChanged;
            _themeService.Dispose();
            _themeService = null;
        }

        _settingsWindow?.Close();
        _settingsWindow = null;

        _trayPopup?.Close();
        _trayPopup = null;

        _hudOverlay?.Close();
        _hudOverlay = null;

        _trayIconService?.Dispose();
        _trayIconService = null;

        _dimmingEngine?.Dispose();
        _dimmingEngine = null;

        if (_singleInstanceMutex != null)
        {
            try
            {
                _singleInstanceMutex.ReleaseMutex();
            }
            catch
            {
                // 若未持有锁则忽略
            }

            _singleInstanceMutex.Dispose();
            _singleInstanceMutex = null;
        }

        base.OnExit(e);
    }
}
