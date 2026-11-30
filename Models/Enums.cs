namespace FocusCurtain.Models;

/// <summary>
/// 窗口高亮策略
/// </summary>
public enum HighlightMode
{
    /// <summary>仅高亮当前激活的窗口（含父子对话框保护）</summary>
    SingleWindow = 0,

    /// <summary>高亮当前激活窗口所属进程的所有可见窗口</summary>
    SameApplication = 1,

    /// <summary>跨应用双窗对照：保留最近 2 个活动窗口同时高亮</summary>
    KeepLastTwoWindows = 2
}

/// <summary>
/// 多显示器变暗模式
/// </summary>
public enum MultiMonitorMode
{
    /// <summary>全局聚焦：仅高亮当前焦点窗口（组），其余所有屏幕变暗</summary>
    GlobalFocus = 0,

    /// <summary>多屏独立：每个屏幕各自保留一个最后激活窗口高亮</summary>
    PerMonitorIndependent = 1,

    /// <summary>仅主屏：仅在主显示器生效，副屏不施加遮罩</summary>
    PrimaryOnly = 2
}

/// <summary>
/// 界面语言设置
/// </summary>
public enum AppLanguage
{
    /// <summary>自动跟随 Windows 系统语言</summary>
    Auto = 0,

    /// <summary>简体中文</summary>
    ZhCn = 1,

    /// <summary>English</summary>
    EnUs = 2
}

/// <summary>
/// 界面视觉主题风格（支持热切换）
/// </summary>
public enum AppTheme
{
    /// <summary>奶油光屿（默认：温暖治愈 · 手账质感）</summary>
    Cream = 0,

    /// <summary>经典极简（清爽克制 · Win11 暗色原生风格）</summary>
    Classic = 1
}

/// <summary>
/// 窗口焦点分类（用于防误伤处理）
/// </summary>
internal enum WindowCategory
{
    /// <summary>普通应用窗口</summary>
    Normal,

    /// <summary>桌面窗口（Progman / WorkerW）— 触发取消变暗</summary>
    Desktop,

    /// <summary>系统组件（任务栏、开始菜单、输入法、托盘等）或本程序自身 — 忽略焦点切换，防止闪烁和遮挡</summary>
    SystemOrIgnored,

    /// <summary>用户白名单应用</summary>
    WhitelistedApp
}
