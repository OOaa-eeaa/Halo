using FocusCurtain.Core;
using FocusCurtain.Native;
using FocusCurtain.Views;
using Drawing = System.Drawing;
using Drawing2D = System.Drawing.Drawing2D;
using DrawingImaging = System.Drawing.Imaging;
using Forms = System.Windows.Forms;
using WpfApplication = System.Windows.Application;

namespace FocusCurtain.Services;

/// <summary>
/// 系统托盘服务：左键弹出主控制卡片，右键弹出自定义双主题圆角 WPF 菜单
/// </summary>
internal sealed class TrayIconService : IDisposable
{
    private readonly DimmingEngine _engine;
    private readonly Action _togglePopupAction;
    private readonly TrayContextMenuWindow _contextMenuWindow;
    private readonly Forms.NotifyIcon _notifyIcon;

    private Drawing.Icon? _activeIcon;
    private Drawing.Icon? _pausedIcon;
    private bool _disposed;

    public TrayIconService(
        DimmingEngine engine,
        SettingsService settingsService,
        StartupService startupService,
        Action togglePopupAction,
        Action openSettingsAction,
        Action exitAction)
    {
        _engine = engine;
        _togglePopupAction = togglePopupAction;

        _activeIcon = CreateTrayIcon(isEnabled: true);
        _pausedIcon = CreateTrayIcon(isEnabled: false);

        _contextMenuWindow = new TrayContextMenuWindow(
            engine,
            settingsService,
            startupService,
            openSettingsAction,
            exitAction);

        _notifyIcon = new Forms.NotifyIcon
        {
            Visible = true
        };

        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left)
            {
                if (_contextMenuWindow.IsVisible)
                    _contextMenuWindow.Hide();
                _togglePopupAction();
            }
            else if (e.Button == Forms.MouseButtons.Right)
            {
                _contextMenuWindow.ShowAtCursor();
            }
        };

        _engine.StateChanged += OnEngineStateChanged;
        LocalizationService.LanguageChanged += OnLanguageChanged;
        SyncIconState();
    }

    private void OnEngineStateChanged(object? sender, EventArgs e) => SyncIconState();
    private void OnLanguageChanged(object? sender, EventArgs e) => SyncIconState();

    private void SyncIconState()
    {
        if (_disposed) return;
        bool enabled = _engine.Settings.IsEnabled;
        _notifyIcon.Icon = enabled ? _activeIcon : _pausedIcon;

        int pct = (int)Math.Round(_engine.Settings.DimOpacity * 100);
        string mode = LocalizationService.Get(_engine.Settings.HighlightMode switch
        {
            Models.HighlightMode.SameApplication => "Str_ModeShortSameApp",
            Models.HighlightMode.KeepLastTwoWindows => "Str_ModeShortDual",
            _ => "Str_ModeShortSingle"
        });

        string tip = enabled
            ? LocalizationService.Format("Str_TrayTipOnFmt", pct, mode)
            : LocalizationService.Get("Str_TrayTipOff");

        _notifyIcon.Text = tip.Length > 63 ? tip[..63] : tip;
    }

    private static Drawing.Icon CreateTrayIcon(bool isEnabled)
    {
        // 直接从程序集 EmbeddedResource 读取 halo-icon.png，高清缩放到 32x32 并通过 Bitmap.GetHicon()
        // 生成原生 Win32 32位 ARGB 图标，彻底避免 pack:// 或 PNG-ICO 解码失败回退到灰色圆点的问题
        using var stream = typeof(TrayIconService).Assembly.GetManifestResourceStream("Halo.Assets.halo-icon.png");
        if (stream != null)
        {
            using var srcBmp = new Drawing.Bitmap(stream);
            using var trayBmp = new Drawing.Bitmap(32, 32, DrawingImaging.PixelFormat.Format32bppArgb);

            using (var g = Drawing.Graphics.FromImage(trayBmp))
            {
                g.SmoothingMode = Drawing2D.SmoothingMode.HighQuality;
                g.InterpolationMode = Drawing2D.InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = Drawing2D.PixelOffsetMode.HighQuality;
                g.Clear(Drawing.Color.Transparent);

                var destRect = new Drawing.Rectangle(0, 0, 32, 32);

                if (isEnabled)
                {
                    g.DrawImage(srcBmp, destRect, 0, 0, srcBmp.Width, srcBmp.Height, Drawing.GraphicsUnit.Pixel);
                }
                else
                {
                    var matrix = new DrawingImaging.ColorMatrix(new float[][]
                    {
                        new float[] { 0.30f, 0.30f, 0.30f, 0f, 0f },
                        new float[] { 0.59f, 0.59f, 0.59f, 0f, 0f },
                        new float[] { 0.11f, 0.11f, 0.11f, 0f, 0f },
                        new float[] { 0f,    0f,    0f,    0.55f, 0f },
                        new float[] { 0f,    0f,    0f,    0f, 1f }
                    });
                    using var attrs = new DrawingImaging.ImageAttributes();
                    attrs.SetColorMatrix(matrix);
                    g.DrawImage(srcBmp, destRect, 0, 0, srcBmp.Width, srcBmp.Height, Drawing.GraphicsUnit.Pixel, attrs);
                }
            }

            IntPtr hTrayIcon = trayBmp.GetHicon();
            try
            {
                using var temp = Drawing.Icon.FromHandle(hTrayIcon);
                return (Drawing.Icon)temp.Clone();
            }
            finally
            {
                NativeMethods.DestroyIcon(hTrayIcon);
            }
        }

        using var bmp = new Drawing.Bitmap(32, 32);
        using var gfx = Drawing.Graphics.FromImage(bmp);
        gfx.SmoothingMode = Drawing2D.SmoothingMode.AntiAlias;
        gfx.Clear(Drawing.Color.Transparent);

        using var bgBrush = new Drawing.SolidBrush(
            isEnabled
                ? Drawing.Color.FromArgb(235, 32, 36, 44)
                : Drawing.Color.FromArgb(140, 120, 125, 135));
        gfx.FillEllipse(bgBrush, 2, 2, 28, 28);

        IntPtr hIcon = bmp.GetHicon();
        try
        {
            using var temp = Drawing.Icon.FromHandle(hIcon);
            return (Drawing.Icon)temp.Clone();
        }
        finally
        {
            NativeMethods.DestroyIcon(hIcon);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _engine.StateChanged -= OnEngineStateChanged;
        LocalizationService.LanguageChanged -= OnLanguageChanged;
        _contextMenuWindow.Close();
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _activeIcon?.Dispose();
        _pausedIcon?.Dispose();
        _activeIcon = null;
        _pausedIcon = null;
    }
}
