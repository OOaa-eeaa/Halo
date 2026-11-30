namespace FocusCurtain.Models;

/// <summary>
/// 昼夜主题独立预设（暗度 + 颜色）
/// </summary>
public sealed class ThemePreset
{
    public double DimOpacity { get; set; } = 0.45;
    public string DimColorHex { get; set; } = AppSettings.PresetBlackHex;

    public void Sanitize(double fallbackOpacity, string fallbackHex)
    {
        DimOpacity = Math.Clamp(DimOpacity, 0.0, 0.95);
        if (string.IsNullOrWhiteSpace(DimColorHex))
        {
            DimColorHex = fallbackHex;
        }
    }
}

/// <summary>
/// 应用全局配置模型（自动持久化至本地 JSON 文件）
/// </summary>
public sealed class AppSettings
{
    public const string PresetBlackHex = "#000000";
    public const string PresetWarmAmberHex = "#1E1205";
    public const string PresetNightBlueHex = "#071226";

    /// <summary>总开关：是否启用变暗效果</summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>遮罩暗度（0.0 ~ 0.95，默认 0.45 即 45%）</summary>
    public double DimOpacity { get; set; } = 0.45;

    /// <summary>当前生效的遮罩颜色（HEX 格式）</summary>
    public string DimColorHex { get; set; } = PresetBlackHex;

    /// <summary>用户自定义取色器保存的颜色（HEX 格式，保留以兼容旧配置）</summary>
    public string CustomColorHex { get; set; } = "#1A1428";

    /// <summary>用户保存的多个自定义色卡列表（HEX 格式，最多 8 个）</summary>
    public List<string> CustomColors { get; set; } = new();

    /// <summary>淡入淡出动画时长（毫秒，默认 180ms）</summary>
    public int FadeDurationMs { get; set; } = 180;

    /// <summary>滚轮/双指无极调光步进百分比（默认 5%，可选 5% / 10%）</summary>
    public int DimStepPercent { get; set; } = 5;

    /// <summary>界面语言（默认自动跟随系统）</summary>
    public AppLanguage Language { get; set; } = AppLanguage.Auto;

    /// <summary>界面视觉主题（默认 Cream 奶油光屿，可选 Classic 经典极简）</summary>
    public AppTheme UiTheme { get; set; } = AppTheme.Cream;

    /// <summary>窗口高亮策略</summary>
    public HighlightMode HighlightMode { get; set; } = HighlightMode.SameApplication;

    /// <summary>多显示器变暗模式</summary>
    public MultiMonitorMode MultiMonitorMode { get; set; } = MultiMonitorMode.GlobalFocus;

    /// <summary>背景微模糊（Phase 4 接入 DWM 模糊渲染）</summary>
    public bool EnableBackgroundBlur { get; set; } = false;

    /// <summary>拖拽窗口或文件时自动平滑透明（Phase 3 接入拖拽检测）</summary>
    public bool EnableDragAutoFade { get; set; } = true;

    /// <summary>全屏应用自动休眠（Phase 3 接入全屏检测）</summary>
    public bool EnableFullscreenPause { get; set; } = true;

    /// <summary>截屏 / 录屏时自动隐藏遮罩（WDA_EXCLUDEFROMCAPTURE，Win10 2004+）</summary>
    public bool HideFromScreenCapture { get; set; } = true;

    /// <summary>沉浸模式：同时调暗系统任务栏（点击仍完全穿透）</summary>
    public bool DimTaskbar { get; set; } = false;

    /// <summary>跟随系统浅色/深色主题自动切换预设</summary>
    public bool FollowSystemTheme { get; set; } = false;

    /// <summary>白天（系统浅色模式）独立预设</summary>
    public ThemePreset DayPreset { get; set; } = new()
    {
        DimOpacity = 0.35,
        DimColorHex = PresetBlackHex
    };

    /// <summary>夜间（系统深色模式）独立预设</summary>
    public ThemePreset NightPreset { get; set; } = new()
    {
        DimOpacity = 0.55,
        DimColorHex = PresetNightBlueHex
    };

    /// <summary>排除列表 1（聚焦时暂停全局变暗，如游戏/全屏视频/截图软件）</summary>
    public List<string> ExcludedProcesses { get; set; } = new();

    /// <summary>排除列表 2（始终保持高亮，永不被遮罩盖暗，如便签/PureRef/桌面歌词/画中画）</summary>
    public List<string> AlwaysBrightProcesses { get; set; } = new();

    /// <summary>一键全局开关快捷键（默认 Ctrl + Alt + D）</summary>
    public HotkeyBinding ToggleHotkey { get; set; } = HotkeyBinding.DefaultToggle();

    /// <summary>按住偷看模式快捷键（默认 Ctrl + Alt + Space）</summary>
    public HotkeyBinding PeekHotkey { get; set; } = HotkeyBinding.DefaultPeek();

    /// <summary>钉住/取消钉住当前窗口常亮快捷键（默认 Ctrl + Alt + P）</summary>
    public HotkeyBinding PinHotkey { get; set; } = HotkeyBinding.DefaultPin();

    /// <summary>触控板双指/滚轮无极调光修饰键（默认 Ctrl + Alt）</summary>
    public HotkeyBinding ScrollDimModifiers { get; set; } = HotkeyBinding.DefaultScrollModifiers();

    /// <summary>规范化并修正越界配置值</summary>
    public void Sanitize()
    {
        DimOpacity = Math.Clamp(DimOpacity, 0.0, 0.95);
        FadeDurationMs = Math.Clamp(FadeDurationMs, 0, 600);
        DimStepPercent = Math.Clamp(DimStepPercent, 1, 25);
        if (string.IsNullOrWhiteSpace(DimColorHex))
            DimColorHex = PresetBlackHex;
        if (string.IsNullOrWhiteSpace(CustomColorHex))
            CustomColorHex = "#1A1428";
        CustomColors ??= new List<string>();
        CustomColors = CustomColors
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Select(c => c.Trim().ToUpperInvariant())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(8)
            .ToList();
        ExcludedProcesses ??= new List<string>();
        AlwaysBrightProcesses ??= new List<string>();
        ToggleHotkey ??= HotkeyBinding.DefaultToggle();
        PeekHotkey ??= HotkeyBinding.DefaultPeek();
        PinHotkey ??= HotkeyBinding.DefaultPin();
        ScrollDimModifiers ??= HotkeyBinding.DefaultScrollModifiers();
        ScrollDimModifiers.VirtualKey = 0;
        DayPreset ??= new ThemePreset { DimOpacity = 0.35, DimColorHex = PresetBlackHex };
        NightPreset ??= new ThemePreset { DimOpacity = 0.55, DimColorHex = PresetNightBlueHex };
        DayPreset.Sanitize(0.35, PresetBlackHex);
        NightPreset.Sanitize(0.55, PresetNightBlueHex);
    }
}
