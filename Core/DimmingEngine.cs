using System.Windows.Media;
using System.Windows.Threading;
using FocusCurtain.Models;
using FocusCurtain.Native;
using FocusCurtain.Views;
using WpfApplication = System.Windows.Application;
using WpfColor = System.Windows.Media.Color;
using WpfColorConverter = System.Windows.Media.ColorConverter;

namespace FocusCurtain.Core;

/// <summary>
/// FocusCurtain 核心变暗引擎：协调多显示器遮罩、焦点监听、高亮策略与 Z-Order 排版
/// </summary>
internal sealed class DimmingEngine : IDisposable
{
    private readonly MonitorManager _monitorManager;
    private readonly WindowEventListener _eventListener;
    private readonly WindowInspector _inspector;
    private readonly FullscreenDetector _fullscreenDetector;

    private readonly Dictionary<IntPtr, DimOverlayWindow> _overlays = new();
    private readonly Dictionary<IntPtr, DimOverlayWindow> _taskbarOverlays = new();
    private readonly HashSet<IntPtr> _overlayHandles = new();
    private readonly Dictionary<IntPtr, IntPtr> _lastActiveByMonitor = new();
    private readonly HashSet<IntPtr> _pinnedWindows = new();
    private HashSet<IntPtr> _currentHighlightedSet = new();

    private readonly DispatcherTimer _debounceTimer;
    private IntPtr _currentForegroundHwnd;
    private IntPtr _previousForegroundHwnd;
    private bool _isPeeking;
    private bool _isSystemDragging;
    private bool _isMouseDragging;
    private bool _isSystemLightTheme;
    private bool _disposed;

    public AppSettings Settings { get; }
    public string? LastActiveProcessName { get; private set; }
    public bool IsPeeking => _isPeeking;
    public bool IsSystemLightTheme => _isSystemLightTheme;

    /// <summary>当启用状态、暗度、颜色、模式或白名单发生变化时触发</summary>
    public event EventHandler? StateChanged;

    public DimmingEngine(AppSettings settings)
    {
        Settings = settings;
        _monitorManager = new MonitorManager();
        _eventListener = new WindowEventListener();
        _inspector = new WindowInspector();
        _fullscreenDetector = new FullscreenDetector(_inspector);

        _debounceTimer = new DispatcherTimer(DispatcherPriority.Normal)
        {
            Interval = TimeSpan.FromMilliseconds(45)
        };
        _debounceTimer.Tick += (_, _) =>
        {
            _debounceTimer.Stop();
            RefreshCurrentState();
        };

        _monitorManager.MonitorsChanged += OnMonitorsChanged;
        _eventListener.ForegroundChanged += OnForegroundChanged;
        _eventListener.WindowLocationChanged += OnWindowLocationChanged;
        _eventListener.WindowStateChanged += OnWindowStateChanged;
        _eventListener.DragMoveStarted += OnSystemDragStarted;
        _eventListener.DragMoveEnded += OnSystemDragEnded;
    }

    public void Start()
    {
        SyncMonitorOverlays();
        _eventListener.Start();

        // 启动时立即针对当前前景窗口应用一次变暗
        IntPtr fg = NativeMethods.GetForegroundWindow();
        if (fg != IntPtr.Zero)
        {
            ApplyDimmingForForeground(fg);
        }
    }

    public void SetEnabled(bool enabled)
    {
        Settings.IsEnabled = enabled;
        if (!enabled)
        {
            FadeOutAll();
        }
        else
        {
            IntPtr fg = NativeMethods.GetForegroundWindow();
            ApplyDimmingForForeground(fg != IntPtr.Zero ? fg : _currentForegroundHwnd);
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetHighlightMode(HighlightMode mode)
    {
        Settings.HighlightMode = mode;
        RefreshCurrentState();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetMultiMonitorMode(MultiMonitorMode mode)
    {
        Settings.MultiMonitorMode = mode;
        RefreshCurrentState();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetOpacity(double opacity)
    {
        Settings.DimOpacity = Math.Clamp(opacity, 0.0, 0.95);
        SyncCurrentThemePreset();
        RefreshCurrentState();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// 按步进（如 ±5%）实时增减暗度，返回调整后的百分比（0 ~ 95）
    /// </summary>
    public int AdjustOpacityByStep(int deltaPercent)
    {
        int current = (int)Math.Round(Settings.DimOpacity * 100.0);
        int next = Math.Clamp(current + deltaPercent, 0, 95);

        if (!Settings.IsEnabled && deltaPercent > 0)
        {
            Settings.IsEnabled = true;
        }

        Settings.DimOpacity = next / 100.0;
        SyncCurrentThemePreset();
        RefreshCurrentState();
        StateChanged?.Invoke(this, EventArgs.Empty);
        return next;
    }

    /// <summary>
    /// 实时开关 DWM 背景微模糊
    /// </summary>
    public void SetBackgroundBlur(bool enabled)
    {
        Settings.EnableBackgroundBlur = enabled;
        foreach (DimOverlayWindow overlay in AllOverlays())
        {
            overlay.SetBackgroundBlur(enabled);
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// 实时开关「截屏 / 录屏隐藏遮罩」（WDA_EXCLUDEFROMCAPTURE）
    /// </summary>
    public void SetExcludeFromCapture(bool exclude)
    {
        Settings.HideFromScreenCapture = exclude;
        foreach (DimOverlayWindow overlay in AllOverlays())
        {
            overlay.SetExcludeFromCapture(exclude);
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// 实时开关「同时调暗任务栏」
    /// </summary>
    public void SetDimTaskbar(bool dimTaskbar)
    {
        Settings.DimTaskbar = dimTaskbar;
        SyncMonitorOverlays();
        RefreshCurrentState();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// 钉住或取消钉住当前前景窗口（保持常亮，支持跨应用多窗对照）
    /// </summary>
    public (bool isPinned, int totalPinned) TogglePinCurrentWindow()
    {
        PrunePinnedWindows();

        IntPtr target = NativeMethods.GetForegroundWindow();
        if (target == IntPtr.Zero || _inspector.ClassifyWindow(target, Settings.ExcludedProcesses) != WindowCategory.Normal)
        {
            target = _currentForegroundHwnd;
        }

        if (target == IntPtr.Zero || !_inspector.IsWindowEligibleForHighlight(target))
            return (false, _pinnedWindows.Count);

        IntPtr root = NativeMethods.GetAncestor(target, NativeConstants.GA_ROOT);
        if (root != IntPtr.Zero) target = root;

        bool isPinned;
        if (_pinnedWindows.Contains(target))
        {
            _pinnedWindows.Remove(target);
            isPinned = false;
        }
        else
        {
            _pinnedWindows.Add(target);
            isPinned = true;
        }

        RefreshCurrentState();
        StateChanged?.Invoke(this, EventArgs.Empty);
        return (isPinned, _pinnedWindows.Count);
    }

    /// <summary>
    /// 系统休眠唤醒 / 锁屏解锁后的自愈：重新同步显示器列表与遮罩 Z-Order
    /// </summary>
    public void RecoverAfterSystemResume()
    {
        if (_disposed) return;

        _isPeeking = false;
        _isSystemDragging = false;
        _isMouseDragging = false;

        _monitorManager.Refresh();
        SyncMonitorOverlays();
        RefreshCurrentState();
    }

    private IEnumerable<DimOverlayWindow> AllOverlays()
    {
        foreach (var o in _overlays.Values) yield return o;
        foreach (var t in _taskbarOverlays.Values) yield return t;
    }

    private void PrunePinnedWindows()
    {
        _pinnedWindows.RemoveWhere(h => !_inspector.IsWindowEligibleForHighlight(h));
    }

    /// <summary>
    /// 同步系统浅色/深色主题状态；若已开启“跟随系统昼夜主题”，立即切换对应预设
    /// </summary>
    public void SetSystemTheme(bool isLightTheme, bool applyPresetIfFollowing = true)
    {
        _isSystemLightTheme = isLightTheme;
        if (applyPresetIfFollowing && Settings.FollowSystemTheme)
        {
            ApplyActiveThemePreset();
        }
    }

    /// <summary>
    /// 开关“跟随系统昼夜主题”模式
    /// </summary>
    public void SetFollowSystemTheme(bool follow)
    {
        Settings.FollowSystemTheme = follow;
        if (follow)
        {
            ApplyActiveThemePreset();
        }
        else
        {
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// 恢复全部默认设置并立即应用到所有遮罩
    /// </summary>
    public void ResetToDefaults()
    {
        ApplySettings(new AppSettings());
    }

    /// <summary>
    /// 将整份配置（导入或重置）同步应用到当前引擎
    /// </summary>
    public void ApplySettings(AppSettings source)
    {
        source.Sanitize();
        Settings.IsEnabled = source.IsEnabled;
        Settings.DimOpacity = source.DimOpacity;
        Settings.DimColorHex = source.DimColorHex;
        Settings.CustomColorHex = source.CustomColorHex;
        Settings.CustomColors.Clear();
        Settings.CustomColors.AddRange(source.CustomColors);
        Settings.FadeDurationMs = source.FadeDurationMs;
        Settings.DimStepPercent = source.DimStepPercent;
        Settings.Language = source.Language;
        Settings.UiTheme = source.UiTheme;
        Settings.HighlightMode = source.HighlightMode;
        Settings.MultiMonitorMode = source.MultiMonitorMode;
        Settings.EnableBackgroundBlur = source.EnableBackgroundBlur;
        Settings.EnableDragAutoFade = source.EnableDragAutoFade;
        Settings.EnableFullscreenPause = source.EnableFullscreenPause;
        Settings.HideFromScreenCapture = source.HideFromScreenCapture;
        Settings.DimTaskbar = source.DimTaskbar;
        Settings.FollowSystemTheme = source.FollowSystemTheme;
        Settings.DayPreset = source.DayPreset;
        Settings.NightPreset = source.NightPreset;
        Settings.ExcludedProcesses.Clear();
        Settings.ExcludedProcesses.AddRange(source.ExcludedProcesses);
        Settings.AlwaysBrightProcesses.Clear();
        Settings.AlwaysBrightProcesses.AddRange(source.AlwaysBrightProcesses);
        Settings.ToggleHotkey = source.ToggleHotkey;
        Settings.PeekHotkey = source.PeekHotkey;
        Settings.PinHotkey = source.PinHotkey;
        Settings.ScrollDimModifiers = source.ScrollDimModifiers;

        SyncMonitorOverlays();

        WpfColor color = ParseColorOrDefault(Settings.DimColorHex);
        foreach (DimOverlayWindow overlay in AllOverlays())
        {
            overlay.SetColor(color);
            overlay.SetBackgroundBlur(Settings.EnableBackgroundBlur);
            overlay.SetExcludeFromCapture(Settings.HideFromScreenCapture);
        }

        if (Settings.FollowSystemTheme)
        {
            ApplyActiveThemePreset();
        }
        else
        {
            RefreshCurrentState();
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void ApplyActiveThemePreset()
    {
        ThemePreset preset = _isSystemLightTheme ? Settings.DayPreset : Settings.NightPreset;
        Settings.DimOpacity = Math.Clamp(preset.DimOpacity, 0.0, 0.95);
        Settings.DimColorHex = preset.DimColorHex;

        WpfColor color = ParseColorOrDefault(Settings.DimColorHex);
        foreach (DimOverlayWindow overlay in _overlays.Values)
        {
            overlay.SetColor(color);
        }

        RefreshCurrentState();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void SyncCurrentThemePreset()
    {
        if (!Settings.FollowSystemTheme)
            return;

        ThemePreset preset = _isSystemLightTheme ? Settings.DayPreset : Settings.NightPreset;
        preset.DimOpacity = Settings.DimOpacity;
        preset.DimColorHex = Settings.DimColorHex;
    }

    /// <summary>
    /// 进入或退出“按住偷看”模式（Peek）
    /// </summary>
    public void SetPeeking(bool peeking)
    {
        if (_isPeeking == peeking) return;
        _isPeeking = peeking;

        if (_isPeeking)
        {
            FadeOutAll();
        }
        else
        {
            RefreshCurrentState();
        }
    }

    /// <summary>
    /// 由鼠标低级钩子报告的左键拖拽状态（拖拽自动透明）
    /// </summary>
    public void SetMouseDragging(bool dragging)
    {
        if (_isMouseDragging == dragging) return;
        _isMouseDragging = dragging;

        if (!Settings.EnableDragAutoFade) return;

        if (IsTemporarilySuppressed)
        {
            FadeOutAll();
        }
        else
        {
            RefreshCurrentState();
        }
    }

    private bool IsTemporarilySuppressed =>
        _isPeeking || (Settings.EnableDragAutoFade && (_isSystemDragging || _isMouseDragging));

    private void OnSystemDragStarted()
    {
        _isSystemDragging = true;
        if (Settings.EnableDragAutoFade)
        {
            RunOnUiThread(FadeOutAll);
        }
    }

    private void OnSystemDragEnded()
    {
        _isSystemDragging = false;
        if (Settings.EnableDragAutoFade)
        {
            RunOnUiThread(RefreshCurrentState);
        }
    }

    public void SetColorHex(string hex)
    {
        Settings.DimColorHex = hex;
        SyncCurrentThemePreset();
        WpfColor color = ParseColorOrDefault(hex);
        foreach (DimOverlayWindow overlay in AllOverlays())
        {
            overlay.SetColor(color);
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public bool IsProcessAlwaysBright(string processName)
    {
        string normalized = NormalizeProcessName(processName);
        if (string.IsNullOrEmpty(normalized)) return false;
        return Settings.AlwaysBrightProcesses.Any(p =>
            string.Equals(NormalizeProcessName(p), normalized, StringComparison.OrdinalIgnoreCase));
    }

    public bool AddAlwaysBrightProcess(string processName)
    {
        string normalized = NormalizeProcessName(processName);
        if (string.IsNullOrEmpty(normalized) || IsProcessAlwaysBright(normalized))
            return false;

        Settings.AlwaysBrightProcesses.Add(normalized);
        RefreshCurrentState();
        StateChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public bool RemoveAlwaysBrightProcess(string processName)
    {
        string normalized = NormalizeProcessName(processName);
        int removed = Settings.AlwaysBrightProcesses.RemoveAll(p =>
            string.Equals(NormalizeProcessName(p), normalized, StringComparison.OrdinalIgnoreCase));

        if (removed > 0)
        {
            RefreshCurrentState();
            StateChanged?.Invoke(this, EventArgs.Empty);
            return true;
        }

        return false;
    }

    public bool IsProcessExcluded(string processName)
    {
        string normalized = NormalizeProcessName(processName);
        if (string.IsNullOrEmpty(normalized)) return false;
        return Settings.ExcludedProcesses.Any(p =>
            string.Equals(NormalizeProcessName(p), normalized, StringComparison.OrdinalIgnoreCase));
    }

    public bool AddExcludedProcess(string processName)
    {
        string normalized = NormalizeProcessName(processName);
        if (string.IsNullOrEmpty(normalized) || IsProcessExcluded(normalized))
            return false;

        Settings.ExcludedProcesses.Add(normalized);
        RefreshCurrentState();
        StateChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public bool RemoveExcludedProcess(string processName)
    {
        string normalized = NormalizeProcessName(processName);
        int removed = Settings.ExcludedProcesses.RemoveAll(p =>
            string.Equals(NormalizeProcessName(p), normalized, StringComparison.OrdinalIgnoreCase));

        if (removed > 0)
        {
            RefreshCurrentState();
            StateChanged?.Invoke(this, EventArgs.Empty);
            return true;
        }

        return false;
    }

    public static string NormalizeProcessName(string processName)
    {
        string trimmed = processName.Trim();
        if (string.IsNullOrEmpty(trimmed)) return string.Empty;
        return trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? trimmed
            : trimmed + ".exe";
    }

    /// <summary>
    /// 自定义取色器实时预览遮罩颜色（不修改持久化配置；若当前未变暗则临时展示背景遮罩以便直观观察）
    /// </summary>
    public void PreviewColorHex(string hex)
    {
        WpfColor color = ParseColorOrDefault(hex);
        double previewOpacity = Settings.DimOpacity > 0.05 ? Settings.DimOpacity : 0.50;

        foreach (MonitorInfo monitor in _monitorManager.Monitors)
        {
            if (!_overlays.TryGetValue(monitor.Handle, out DimOverlayWindow? overlay))
                continue;

            overlay.SetColor(color);
            if (!Settings.IsEnabled || _currentHighlightedSet.Count == 0)
            {
                overlay.PlaceAt(monitor.OverlayBounds, NativeConstants.HWND_TOP, targetIsTopmost: false);
                overlay.FadeTo(previewOpacity, 90);
            }
        }
    }

    /// <summary>
    /// 结束颜色实时预览并恢复已保存的颜色与正常变暗状态
    /// </summary>
    public void EndColorPreview()
    {
        WpfColor savedColor = ParseColorOrDefault(Settings.DimColorHex);
        foreach (DimOverlayWindow overlay in _overlays.Values)
        {
            overlay.SetColor(savedColor);
        }

        RefreshCurrentState();
    }

    public void RefreshCurrentState()
    {
        if (_disposed) return;

        if (!Settings.IsEnabled || IsTemporarilySuppressed)
        {
            FadeOutAll();
            return;
        }

        IntPtr fg = NativeMethods.GetForegroundWindow();
        if (fg != IntPtr.Zero)
        {
            WindowCategory fgCategory = _inspector.ClassifyWindow(fg, Settings.ExcludedProcesses);
            if (fgCategory == WindowCategory.Normal || fgCategory == WindowCategory.WhitelistedApp || fgCategory == WindowCategory.Desktop)
            {
                ApplyDimmingForForeground(fg);
                return;
            }
        }

        // 若前台窗口为空或落到了系统壳层（常见于刚关闭/最小化最上层应用后）：
        // 1. 先检查原记录的前台窗口是否依然存活可见
        if (_currentForegroundHwnd != IntPtr.Zero && _inspector.IsWindowEligibleForHighlight(_currentForegroundHwnd))
        {
            ApplyDimmingForForeground(_currentForegroundHwnd);
            return;
        }

        // 2. 原最上层应用已关闭或最小化：自动按 Z-Order 顺延高亮下一层可见应用；若只剩桌面则自动取消变暗
        IntPtr nextTopWindow = _inspector.FindTopMostNormalWindow(_overlayHandles, Settings.ExcludedProcesses);
        if (nextTopWindow != IntPtr.Zero)
        {
            ApplyDimmingForForeground(nextTopWindow);
        }
        else
        {
            _currentForegroundHwnd = IntPtr.Zero;
            _currentHighlightedSet.Clear();
            FadeOutAll();
        }
    }

    private void OnMonitorsChanged(object? sender, EventArgs e)
    {
        RunOnUiThread(() =>
        {
            SyncMonitorOverlays();
            RefreshCurrentState();
        });
    }

    private void OnForegroundChanged(IntPtr hwnd)
    {
        RunOnUiThread(() => ApplyDimmingForForeground(hwnd));
    }

    private void OnWindowLocationChanged(IntPtr hwnd)
    {
        if (!Settings.IsEnabled) return;

        // 仅当发生移动/缩放的是当前高亮窗口组中的窗口时才触发防抖刷新，避免无谓开销
        if (_currentHighlightedSet.Contains(hwnd) || hwnd == _currentForegroundHwnd)
        {
            RunOnUiThread(ScheduleDebouncedRefresh);
        }
    }

    private void OnWindowStateChanged(IntPtr hwnd)
    {
        if (!Settings.IsEnabled) return;

        if (_currentHighlightedSet.Contains(hwnd) || hwnd == _currentForegroundHwnd)
        {
            RunOnUiThread(ScheduleDebouncedRefresh);
        }
    }

    private void ScheduleDebouncedRefresh()
    {
        _debounceTimer.Stop();
        _debounceTimer.Start();
    }

    private void SyncMonitorOverlays()
    {
        var activeHandles = new HashSet<IntPtr>();
        WpfColor color = ParseColorOrDefault(Settings.DimColorHex);

        foreach (MonitorInfo monitor in _monitorManager.Monitors)
        {
            activeHandles.Add(monitor.Handle);
            if (!_overlays.ContainsKey(monitor.Handle))
            {
                var overlay = new DimOverlayWindow(monitor.Handle);
                overlay.SetColor(color);
                overlay.SetBackgroundBlur(Settings.EnableBackgroundBlur);
                overlay.SetExcludeFromCapture(Settings.HideFromScreenCapture);
                overlay.EnsureCreated();
                _overlays[monitor.Handle] = overlay;
                if (overlay.Handle != IntPtr.Zero)
                {
                    _overlayHandles.Add(overlay.Handle);
                }
            }

            // 按需同步任务栏专属穿透遮罩条（仅开启「同时调暗任务栏」时创建）
            if (Settings.DimTaskbar)
            {
                if (!_taskbarOverlays.ContainsKey(monitor.Handle))
                {
                    var tbOverlay = new DimOverlayWindow(monitor.Handle);
                    tbOverlay.SetColor(color);
                    tbOverlay.SetBackgroundBlur(Settings.EnableBackgroundBlur);
                    tbOverlay.SetExcludeFromCapture(Settings.HideFromScreenCapture);
                    tbOverlay.EnsureCreated();
                    _taskbarOverlays[monitor.Handle] = tbOverlay;
                    if (tbOverlay.Handle != IntPtr.Zero)
                    {
                        _overlayHandles.Add(tbOverlay.Handle);
                    }
                }
            }
        }

        if (!Settings.DimTaskbar && _taskbarOverlays.Count > 0)
        {
            foreach (DimOverlayWindow tb in _taskbarOverlays.Values)
            {
                _overlayHandles.Remove(tb.Handle);
                tb.Close();
            }
            _taskbarOverlays.Clear();
        }

        // 清理已断开的显示器遮罩
        var staleHandles = _overlays.Keys.Where(h => !activeHandles.Contains(h)).ToList();
        foreach (IntPtr stale in staleHandles)
        {
            if (_overlays.Remove(stale, out DimOverlayWindow? overlay))
            {
                _overlayHandles.Remove(overlay.Handle);
                overlay.Close();
            }

            if (_taskbarOverlays.Remove(stale, out DimOverlayWindow? tbOverlay))
            {
                _overlayHandles.Remove(tbOverlay.Handle);
                tbOverlay.Close();
            }

            _lastActiveByMonitor.Remove(stale);
        }
    }

    private void ApplyDimmingForForeground(IntPtr hwnd)
    {
        if (_disposed) return;

        if (!Settings.IsEnabled || IsTemporarilySuppressed)
        {
            FadeOutAll();
            return;
        }

        WindowCategory category = _inspector.ClassifyWindow(hwnd, Settings.ExcludedProcesses);

        switch (category)
        {
            case WindowCategory.Desktop:
            case WindowCategory.WhitelistedApp:
                _currentHighlightedSet.Clear();
                FadeOutAll();
                return;

            case WindowCategory.SystemOrIgnored:
                // 若原前台窗口依然可见，说明只是点击了任务栏/开始菜单/输入法，保持当前遮罩状态不闪烁
                if (_currentForegroundHwnd != IntPtr.Zero && _inspector.IsWindowEligibleForHighlight(_currentForegroundHwnd))
                    return;

                // 原前台窗口已关闭或最小化且焦点落到了系统壳层：自动顺延高亮下一层应用或取消变暗
                IntPtr fallbackTop = _inspector.FindTopMostNormalWindow(_overlayHandles, Settings.ExcludedProcesses);
                if (fallbackTop != IntPtr.Zero && fallbackTop != hwnd)
                {
                    ApplyDimmingForForeground(fallbackTop);
                }
                else
                {
                    _currentForegroundHwnd = IntPtr.Zero;
                    _currentHighlightedSet.Clear();
                    FadeOutAll();
                }
                return;
        }

        // 全屏应用自动休眠（视频、游戏、PPT 演示等）
        if (Settings.EnableFullscreenPause && _fullscreenDetector.IsFullscreenWindow(hwnd))
        {
            _currentHighlightedSet.Clear();
            FadeOutAll();
            return;
        }

        if (_currentForegroundHwnd != IntPtr.Zero && _currentForegroundHwnd != hwnd)
        {
            _previousForegroundHwnd = _currentForegroundHwnd;
        }
        _currentForegroundHwnd = hwnd;

        string? procName = _inspector.GetProcessName(hwnd);
        if (!string.IsNullOrEmpty(procName))
        {
            LastActiveProcessName = procName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                ? procName
                : procName + ".exe";
        }

        // 记录当前窗口所属的显示器（用于多屏独立模式）
        IntPtr primaryMonitorOfFg = NativeMethods.MonitorFromWindow(hwnd, NativeConstants.MONITOR_DEFAULTTONEAREST);
        if (primaryMonitorOfFg != IntPtr.Zero)
        {
            _lastActiveByMonitor[primaryMonitorOfFg] = hwnd;
        }

        // 获取需要高亮的窗口集合（按 Z-Order 从高到低）
        HighlightMode baseQueryMode = Settings.HighlightMode == HighlightMode.SameApplication
            ? HighlightMode.SameApplication
            : HighlightMode.SingleWindow;

        List<IntPtr> foregroundGroup = _inspector.GetHighlightedWindows(
            hwnd,
            baseQueryMode,
            _overlayHandles);

        // 1. 跨应用双窗对照模式：合并上一个活动窗口（含其父子保护链）
        if (Settings.HighlightMode == HighlightMode.KeepLastTwoWindows
            && _previousForegroundHwnd != IntPtr.Zero
            && _previousForegroundHwnd != hwnd
            && _inspector.IsWindowEligibleForHighlight(_previousForegroundHwnd))
        {
            List<IntPtr> prevGroup = _inspector.GetHighlightedWindows(
                _previousForegroundHwnd,
                HighlightMode.SingleWindow,
                _overlayHandles);
            MergeUnique(foregroundGroup, prevGroup);
        }

        // 2. 合并用户通过快捷键钉住的常亮窗口
        PrunePinnedWindows();
        foreach (IntPtr pinned in _pinnedWindows)
        {
            if (!foregroundGroup.Contains(pinned))
            {
                foregroundGroup.Add(pinned);
            }
        }

        // 3. 合并“始终保持高亮”白名单应用的所有可见窗口（如便签、PureRef、桌面歌词、画中画）
        if (Settings.AlwaysBrightProcesses.Count > 0)
        {
            List<IntPtr> alwaysBright = _inspector.GetAlwaysBrightWindows(
                Settings.AlwaysBrightProcesses,
                _overlayHandles);
            MergeUnique(foregroundGroup, alwaysBright);
        }

        _currentHighlightedSet = new HashSet<IntPtr>(foregroundGroup);

        // 为每个物理显示器分别计算遮罩的 Z-Order 与透明度
        foreach (MonitorInfo monitor in _monitorManager.Monitors)
        {
            if (!_overlays.TryGetValue(monitor.Handle, out DimOverlayWindow? overlay))
                continue;

            // 仅主屏模式：副屏不施加遮罩（含任务栏遮罩条）
            if (Settings.MultiMonitorMode == MultiMonitorMode.PrimaryOnly && !monitor.IsPrimary)
            {
                overlay.FadeTo(0.0, Settings.FadeDurationMs);
                FadeTaskbarOverlay(monitor.Handle, 0.0);
                continue;
            }

            List<IntPtr> monitorHighlights = FilterWindowsOnMonitor(foregroundGroup, monitor.OverlayBounds);

            // 多屏独立模式：如果当前焦点窗口组不在本屏幕，则保留本屏最后激活的窗口高亮
            if (monitorHighlights.Count == 0 && Settings.MultiMonitorMode == MultiMonitorMode.PerMonitorIndependent)
            {
                if (_lastActiveByMonitor.TryGetValue(monitor.Handle, out IntPtr lastHwnd)
                    && _inspector.IsWindowEligibleForHighlight(lastHwnd))
                {
                    List<IntPtr> lastGroup = _inspector.GetHighlightedWindows(
                        lastHwnd,
                        baseQueryMode,
                        _overlayHandles);
                    monitorHighlights = FilterWindowsOnMonitor(lastGroup, monitor.OverlayBounds);
                }
            }

            if (monitorHighlights.Count > 0)
            {
                // 同应用 / 双窗对照 / 钉住窗口 / 常亮白名单：将多个高亮窗口聚拢在遮罩正上方，避免夹层窗口逃逸
                if (monitorHighlights.Count > 1)
                {
                    GroupSameAppWindows(monitorHighlights);
                }

                // 将遮罩放置在该屏幕所有高亮窗口中最底层那个窗口的正下方
                IntPtr lowestHighlighted = monitorHighlights[^1];
                bool isTopmost = _inspector.IsWindowTopmost(lowestHighlighted);
                overlay.PlaceAt(monitor.OverlayBounds, lowestHighlighted, isTopmost);
                overlay.FadeTo(Settings.DimOpacity, Settings.FadeDurationMs);
            }
            else
            {
                // 该屏幕无高亮窗口：遮罩置于普通窗口最顶层（HWND_TOP，但位于任务栏等 Topmost 窗口之下）
                overlay.PlaceAt(monitor.OverlayBounds, NativeConstants.HWND_TOP, targetIsTopmost: false);
                overlay.FadeTo(Settings.DimOpacity, Settings.FadeDurationMs);
            }

            // 若开启「同时调暗任务栏」，同步更新该屏幕任务栏区域的顶层穿透遮罩条
            UpdateTaskbarOverlayForMonitor(monitor, Settings.DimOpacity);
        }
    }

    private void GroupSameAppWindows(List<IntPtr> orderedHighlights)
    {
        bool anchorTopmost = _inspector.IsWindowTopmost(orderedHighlights[0]);
        IntPtr prevHwnd = orderedHighlights[0];

        const uint flags = NativeConstants.SWP_NOMOVE
                         | NativeConstants.SWP_NOSIZE
                         | NativeConstants.SWP_NOACTIVATE
                         | NativeConstants.SWP_NOOWNERZORDER;

        for (int i = 1; i < orderedHighlights.Count; i++)
        {
            IntPtr curr = orderedHighlights[i];
            if (_inspector.IsWindowTopmost(curr) != anchorTopmost)
                continue;

            // 若 curr 已经紧贴在 prevHwnd 正下方，则跳过，避免无谓重排
            IntPtr nextOfPrev = NativeMethods.GetWindow(prevHwnd, NativeConstants.GW_HWNDNEXT);
            if (nextOfPrev != curr)
            {
                NativeMethods.SetWindowPos(curr, prevHwnd, 0, 0, 0, 0, flags);
            }

            prevHwnd = curr;
        }
    }

    private List<IntPtr> FilterWindowsOnMonitor(List<IntPtr> windows, RECT monitorBounds)
    {
        var result = new List<IntPtr>();
        foreach (IntPtr hwnd in windows)
        {
            RECT rect = _inspector.GetWindowBounds(hwnd);
            if (rect.IntersectsWith(monitorBounds))
            {
                result.Add(hwnd);
            }
        }

        return result;
    }

    private static void MergeUnique(List<IntPtr> target, List<IntPtr> additions)
    {
        foreach (IntPtr h in additions)
        {
            if (!target.Contains(h))
            {
                target.Add(h);
            }
        }
    }

    private void UpdateTaskbarOverlayForMonitor(MonitorInfo monitor, double opacity)
    {
        if (!Settings.DimTaskbar || !_taskbarOverlays.TryGetValue(monitor.Handle, out DimOverlayWindow? tbOverlay))
            return;

        RECT tbRect = ComputeTaskbarStripRect(monitor.MonitorBounds, monitor.WorkAreaBounds);
        if (tbRect.IsEmpty)
        {
            tbOverlay.FadeTo(0.0, Settings.FadeDurationMs);
            return;
        }

        tbOverlay.PlaceAt(tbRect, NativeConstants.HWND_TOPMOST, targetIsTopmost: true);
        tbOverlay.FadeTo(opacity, Settings.FadeDurationMs);
    }

    private void FadeTaskbarOverlay(IntPtr monitorHandle, double opacity)
    {
        if (_taskbarOverlays.TryGetValue(monitorHandle, out DimOverlayWindow? tbOverlay))
        {
            tbOverlay.FadeTo(opacity, Settings.FadeDurationMs);
        }
    }

    private static RECT ComputeTaskbarStripRect(RECT monitor, RECT work)
    {
        if (work.Bottom < monitor.Bottom)
            return new RECT { Left = monitor.Left, Top = work.Bottom, Right = monitor.Right, Bottom = monitor.Bottom };
        if (work.Top > monitor.Top)
            return new RECT { Left = monitor.Left, Top = monitor.Top, Right = monitor.Right, Bottom = work.Top };
        if (work.Left > monitor.Left)
            return new RECT { Left = monitor.Left, Top = monitor.Top, Right = work.Left, Bottom = monitor.Bottom };
        if (work.Right < monitor.Right)
            return new RECT { Left = work.Right, Top = monitor.Top, Right = monitor.Right, Bottom = monitor.Bottom };

        return default;
    }

    private void FadeOutAll()
    {
        foreach (DimOverlayWindow overlay in AllOverlays())
        {
            overlay.FadeTo(0.0, Settings.FadeDurationMs);
        }
    }

    private static WpfColor ParseColorOrDefault(string hex)
    {
        try
        {
            if (WpfColorConverter.ConvertFromString(hex) is WpfColor color)
                return color;
        }
        catch
        {
            // 回退到默认纯黑
        }

        return Colors.Black;
    }

    private static void RunOnUiThread(Action action)
    {
        Dispatcher? dispatcher = WpfApplication.Current?.Dispatcher;
        if (dispatcher == null) return;

        if (dispatcher.CheckAccess())
        {
            action();
        }
        else
        {
            dispatcher.BeginInvoke(action);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _debounceTimer.Stop();
        _monitorManager.MonitorsChanged -= OnMonitorsChanged;
        _eventListener.ForegroundChanged -= OnForegroundChanged;
        _eventListener.WindowLocationChanged -= OnWindowLocationChanged;
        _eventListener.WindowStateChanged -= OnWindowStateChanged;
        _eventListener.DragMoveStarted -= OnSystemDragStarted;
        _eventListener.DragMoveEnded -= OnSystemDragEnded;

        _eventListener.Dispose();
        _monitorManager.Dispose();

        foreach (DimOverlayWindow overlay in AllOverlays())
        {
            overlay.Close();
        }

        _overlays.Clear();
        _taskbarOverlays.Clear();
        _overlayHandles.Clear();
    }
}
