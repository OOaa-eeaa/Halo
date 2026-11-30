using System.Globalization;
using System.Windows;
using FocusCurtain.Models;
using WpfApplication = System.Windows.Application;

namespace FocusCurtain.Services;

/// <summary>
/// 多语言实时切换服务（支持 自动跟随系统 / 简体中文 / English，无需重启立即生效）
/// </summary>
internal static class LocalizationService
{
    private const string ZhUri = "pack://application:,,,/Halo;component/Resources/Strings.zh-CN.xaml";
    private const string EnUri = "pack://application:,,,/Halo;component/Resources/Strings.en-US.xaml";

    private static ResourceDictionary? _currentDict;

    public static event EventHandler? LanguageChanged;

    public static bool IsChineseActive { get; private set; } = true;

    public static void ApplyLanguage(AppLanguage language)
    {
        bool useChinese = language switch
        {
            AppLanguage.ZhCn => true,
            AppLanguage.EnUs => false,
            _ => CultureInfo.CurrentUICulture.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase)
        };

        IsChineseActive = useChinese;

        WpfApplication? app = WpfApplication.Current;
        if (app == null) return;

        var newDict = new ResourceDictionary
        {
            Source = new Uri(useChinese ? ZhUri : EnUri, UriKind.Absolute)
        };

        // 移除旧语言字典（包含 App.xaml 默认合并的 Strings.*.xaml）
        var toRemove = app.Resources.MergedDictionaries
            .Where(d => d == _currentDict || (d.Source?.OriginalString.Contains("Resources/Strings.", StringComparison.OrdinalIgnoreCase) == true))
            .ToList();

        foreach (ResourceDictionary old in toRemove)
        {
            app.Resources.MergedDictionaries.Remove(old);
        }

        app.Resources.MergedDictionaries.Add(newDict);
        _currentDict = newDict;

        LanguageChanged?.Invoke(null, EventArgs.Empty);
    }

    public static string Get(string key)
    {
        if (WpfApplication.Current?.TryFindResource(key) is string str)
            return str;

        return key;
    }

    public static string Format(string key, params object[] args)
    {
        return string.Format(Get(key), args);
    }
}
