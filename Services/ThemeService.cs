using Microsoft.Win32;

namespace FocusCurtain.Services;

/// <summary>
/// Windows 浅色/深色系统主题监听器
/// </summary>
internal sealed class ThemeService : IDisposable
{
    private const string PersonalizeKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string AppsUseLightThemeValue = "AppsUseLightTheme";

    private bool _lastIsLightTheme;
    private bool _disposed;

    /// <summary>true 表示当前系统为浅色模式（白天），false 表示深色模式（夜间）</summary>
    public bool IsSystemLightTheme => _lastIsLightTheme;

    /// <summary>当系统在浅色/深色模式间切换时触发（参数为新的 IsSystemLightTheme）</summary>
    public event Action<bool>? SystemThemeChanged;

    public ThemeService()
    {
        _lastIsLightTheme = ReadSystemLightTheme();
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
    }

    public static bool ReadSystemLightTheme()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(PersonalizeKeyPath, writable: false);
            object? val = key?.GetValue(AppsUseLightThemeValue);
            if (val is int intVal)
            {
                return intVal != 0;
            }
        }
        catch
        {
            // 读取失败时默认视为深色模式
        }

        return false;
    }

    private void OnUserPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category != UserPreferenceCategory.General)
            return;

        bool current = ReadSystemLightTheme();
        if (current != _lastIsLightTheme)
        {
            _lastIsLightTheme = current;
            SystemThemeChanged?.Invoke(current);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
    }
}
