using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using WpfColor = System.Windows.Media.Color;
using WpfColorConverter = System.Windows.Media.ColorConverter;
using WpfPoint = System.Windows.Point;

namespace FocusCurtain.Views;

/// <summary>
/// 全色域双主题自定义取色器：
/// 上方 2D 色盘为全色域色相×饱和度谱（H×S），下方明暗条随上方选色实时联动更新（纯黑 -> 当前色）
/// </summary>
public partial class ColorPickerDialog : Window
{
    private double _hue;        // 0 ~ 360
    private double _saturation; // 0 ~ 1
    private double _value;      // 0 ~ 1
    private bool _isDraggingSpectrum;
    private bool _isDraggingValue;
    private bool _suppressHexEvent;
    private readonly Action<string>? _onColorPreview;

    public string SelectedHex { get; private set; } = "#1A1428";

    public ColorPickerDialog(string initialHex, Action<string>? onColorPreview = null)
    {
        _onColorPreview = onColorPreview;
        InitializeComponent();
        SelectedHex = string.IsNullOrWhiteSpace(initialHex) ? "#1A1428" : initialHex;

        Loaded += (_, _) => ApplyColorFromHex(SelectedHex);
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left)
        {
            DragMove();
        }
    }

    private void ApplyColorFromHex(string hex)
    {
        try
        {
            if (WpfColorConverter.ConvertFromString(hex) is WpfColor color)
            {
                RgbToHsv(color, out _hue, out _saturation, out _value);
                UpdateVisuals(updateHexText: true);
                return;
            }
        }
        catch
        {
            // ignore invalid
        }

        _hue = 220;
        _saturation = 0.55;
        _value = 0.25;
        UpdateVisuals(updateHexText: true);
    }

    private void UpdateVisuals(bool updateHexText)
    {
        // 1. 下方明暗条右侧终点色实时跟随上方全色域所选色（全亮度 V=1.0）
        WpfColor topPickedFullBright = HsvToRgb(_hue, _saturation, 1.0);
        ValueBarRightStop.Color = topPickedFullBright;

        // 2. 计算最终合成色并刷新预览色块，同时实时同步背景遮罩预览
        WpfColor finalColor = HsvToRgb(_hue, _saturation, _value);
        SelectedHex = $"#{finalColor.R:X2}{finalColor.G:X2}{finalColor.B:X2}";
        PreviewSwatch.Background = new SolidColorBrush(finalColor);
        _onColorPreview?.Invoke(SelectedHex);

        // 3. 更新上方全色域色盘游标位置（X=色相, Y=1-饱和度）
        if (SpectrumCanvas.ActualWidth > 0 && SpectrumCanvas.ActualHeight > 0)
        {
            double sx = (_hue / 360.0) * SpectrumCanvas.ActualWidth;
            double sy = (1.0 - _saturation) * SpectrumCanvas.ActualHeight;
            Canvas.SetLeft(SpectrumThumb, sx - SpectrumThumb.Width / 2);
            Canvas.SetTop(SpectrumThumb, sy - SpectrumThumb.Height / 2);
            SpectrumThumb.Fill = new SolidColorBrush(topPickedFullBright);
        }

        // 4. 更新下方明暗条滑块位置（X=明度 V）
        if (ValueCanvas.ActualWidth > 0 && ValueCanvas.ActualHeight > 0)
        {
            double vx = _value * ValueCanvas.ActualWidth;
            double clampedLeft = Math.Clamp(vx - ValueThumb.Width / 2, 1, Math.Max(1, ValueCanvas.ActualWidth - ValueThumb.Width - 1));
            Canvas.SetLeft(ValueThumb, clampedLeft);
            Canvas.SetTop(ValueThumb, (ValueCanvas.ActualHeight - ValueThumb.Height) / 2);
        }

        if (updateHexText)
        {
            _suppressHexEvent = true;
            HexInput.Text = SelectedHex;
            _suppressHexEvent = false;
        }
    }

    private void SpectrumCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _isDraggingSpectrum = true;
        SpectrumCanvas.CaptureMouse();
        UpdateSpectrumFromPoint(e.GetPosition(SpectrumCanvas));
    }

    private void SpectrumCanvas_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (_isDraggingSpectrum)
        {
            UpdateSpectrumFromPoint(e.GetPosition(SpectrumCanvas));
        }
    }

    private void SpectrumCanvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_isDraggingSpectrum)
        {
            _isDraggingSpectrum = false;
            SpectrumCanvas.ReleaseMouseCapture();
        }
    }

    private void UpdateSpectrumFromPoint(WpfPoint pt)
    {
        if (SpectrumCanvas.ActualWidth <= 0 || SpectrumCanvas.ActualHeight <= 0) return;

        _hue = Math.Clamp(pt.X / SpectrumCanvas.ActualWidth, 0.0, 0.9999) * 360.0;
        _saturation = Math.Clamp(1.0 - (pt.Y / SpectrumCanvas.ActualHeight), 0.0, 1.0);

        // 若此前处于纯黑（V=0），在上方选新颜色时自动给一个舒适可见的明度以便立即可见
        if (_value < 0.05)
        {
            _value = 0.35;
        }

        UpdateVisuals(updateHexText: true);
    }

    private void ValueCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _isDraggingValue = true;
        ValueCanvas.CaptureMouse();
        UpdateValueFromPoint(e.GetPosition(ValueCanvas));
    }

    private void ValueCanvas_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (_isDraggingValue)
        {
            UpdateValueFromPoint(e.GetPosition(ValueCanvas));
        }
    }

    private void ValueCanvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_isDraggingValue)
        {
            _isDraggingValue = false;
            ValueCanvas.ReleaseMouseCapture();
        }
    }

    private void UpdateValueFromPoint(WpfPoint pt)
    {
        if (ValueCanvas.ActualWidth <= 0) return;
        _value = Math.Clamp(pt.X / ValueCanvas.ActualWidth, 0.0, 1.0);
        UpdateVisuals(updateHexText: true);
    }

    private void HexInput_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressHexEvent) return;
        string text = HexInput.Text.Trim();
        if (!text.StartsWith('#'))
        {
            text = "#" + text;
        }

        if (text.Length == 7)
        {
            try
            {
                if (WpfColorConverter.ConvertFromString(text) is WpfColor color)
                {
                    RgbToHsv(color, out _hue, out _saturation, out _value);
                    UpdateVisuals(updateHexText: false);
                }
            }
            catch
            {
                // 等待有效 HEX 输入
            }
        }
    }

    private void ConfirmButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private static WpfColor HsvToRgb(double h, double s, double v)
    {
        double c = v * s;
        double x = c * (1 - Math.Abs((h / 60.0) % 2 - 1));
        double m = v - c;

        double r = 0, g = 0, b = 0;
        if (h < 60) { r = c; g = x; }
        else if (h < 120) { r = x; g = c; }
        else if (h < 180) { g = c; b = x; }
        else if (h < 240) { g = x; b = c; }
        else if (h < 300) { r = x; b = c; }
        else { r = c; b = x; }

        return WpfColor.FromRgb(
            (byte)Math.Round((r + m) * 255),
            (byte)Math.Round((g + m) * 255),
            (byte)Math.Round((b + m) * 255));
    }

    private static void RgbToHsv(WpfColor color, out double h, out double s, out double v)
    {
        double r = color.R / 255.0;
        double g = color.G / 255.0;
        double b = color.B / 255.0;

        double max = Math.Max(r, Math.Max(g, b));
        double min = Math.Min(r, Math.Min(g, b));
        double delta = max - min;

        v = max;
        s = max == 0 ? 0 : delta / max;

        if (delta == 0)
        {
            h = 0;
        }
        else if (max == r)
        {
            h = 60 * (((g - b) / delta) % 6);
        }
        else if (max == g)
        {
            h = 60 * (((b - r) / delta) + 2);
        }
        else
        {
            h = 60 * (((r - g) / delta) + 4);
        }

        if (h < 0) h += 360;
    }
}
