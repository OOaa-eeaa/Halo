using System.Windows;
using FocusCurtain.Models;
using WpfApplication = System.Windows.Application;

namespace FocusCurtain.Services;

/// <summary>
/// 双主题热切换管理器（支持 奶油光屿 Cream / 经典极简 Classic 毫秒级实时切换，无需重启）
/// </summary>
internal static class ThemeManager
{
    private const string CreamThemeUri = "pack://application:,,,/Halo;component/Resources/Themes/CreamTheme.xaml";
    private const string ClassicThemeUri = "pack://application:,,,/Halo;component/Resources/Themes/ClassicTheme.xaml";

    private static ResourceDictionary? _currentThemeDict;

    public static AppTheme CurrentTheme { get; private set; } = AppTheme.Cream;

    public static event EventHandler<AppTheme>? ThemeChanged;

    public static void ApplyTheme(AppTheme theme)
    {
        CurrentTheme = theme;

        WpfApplication? app = WpfApplication.Current;
        if (app == null) return;

        string uriStr = theme == AppTheme.Classic ? ClassicThemeUri : CreamThemeUri;
        var newDict = new ResourceDictionary
        {
            Source = new Uri(uriStr, UriKind.Absolute)
        };

        var toRemove = app.Resources.MergedDictionaries
            .Where(d => d == _currentThemeDict
                     || (d.Source?.OriginalString.Contains("Resources/Themes/", StringComparison.OrdinalIgnoreCase) == true))
            .ToList();

        foreach (ResourceDictionary old in toRemove)
        {
            app.Resources.MergedDictionaries.Remove(old);
        }

        app.Resources.MergedDictionaries.Add(newDict);
        _currentThemeDict = newDict;

        ThemeChanged?.Invoke(null, theme);
    }
}
