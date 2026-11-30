using FocusCurtain.Native;

namespace FocusCurtain.Models;

/// <summary>
/// 物理显示器信息（全部为物理像素坐标，兼容 Per-Monitor DPI v2）
/// </summary>
internal sealed class MonitorInfo
{
    public IntPtr Handle { get; init; }
    public string DeviceName { get; init; } = string.Empty;
    public bool IsPrimary { get; init; }

    /// <summary>显示器完整物理像素区域</summary>
    public RECT MonitorBounds { get; init; }

    /// <summary>显示器工作区（排除任务栏），用于防止遮罩覆盖任务栏</summary>
    public RECT WorkAreaBounds { get; init; }

    /// <summary>实际用于放置遮罩的区域</summary>
    public RECT OverlayBounds => WorkAreaBounds.IsEmpty ? MonitorBounds : WorkAreaBounds;
}
