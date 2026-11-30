using System.Runtime.InteropServices;
using FocusCurtain.Models;
using FocusCurtain.Native;
using Microsoft.Win32;

namespace FocusCurtain.Core;

/// <summary>
/// 物理显示器管理器：枚举多显示器物理像素区域并监听显示设置变更
/// </summary>
internal sealed class MonitorManager : IDisposable
{
    private bool _disposed;

    public IReadOnlyList<MonitorInfo> Monitors { get; private set; } = Array.Empty<MonitorInfo>();

    public event EventHandler? MonitorsChanged;

    public MonitorManager()
    {
        Refresh();
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
    }

    public void Refresh()
    {
        var list = new List<MonitorInfo>();

        NativeMethods.EnumDisplayMonitors(
            IntPtr.Zero,
            IntPtr.Zero,
            (IntPtr hMonitor, IntPtr _, ref RECT _, IntPtr _) =>
            {
                var info = new MONITORINFOEX { cbSize = Marshal.SizeOf<MONITORINFOEX>() };
                if (NativeMethods.GetMonitorInfo(hMonitor, ref info))
                {
                    list.Add(new MonitorInfo
                    {
                        Handle = hMonitor,
                        DeviceName = info.szDevice,
                        IsPrimary = (info.dwFlags & NativeConstants.MONITORINFOF_PRIMARY) != 0,
                        MonitorBounds = info.rcMonitor,
                        WorkAreaBounds = info.rcWork
                    });
                }

                return true;
            },
            IntPtr.Zero);

        Monitors = list;
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        Refresh();
        MonitorsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
    }
}
