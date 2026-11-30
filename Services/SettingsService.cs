using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using FocusCurtain.Models;

namespace FocusCurtain.Services;

/// <summary>
/// 本地 JSON 配置持久化服务（支持原子写入与 300ms 高频调光防抖落盘）
/// 存储路径：%LocalAppData%\FocusCurtain\settings.json
/// </summary>
internal sealed class SettingsService : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly object _syncLock = new();
    private System.Threading.Timer? _debounceTimer;
    private AppSettings? _pendingSettings;
    private bool _disposed;

    public string SettingsFilePath { get; }

    public SettingsService(string? customDirectory = null)
    {
        if (customDirectory != null)
        {
            SettingsFilePath = Path.Combine(customDirectory, "settings.json");
            return;
        }

        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string haloDir = Path.Combine(localAppData, "Halo");
        SettingsFilePath = Path.Combine(haloDir, "settings.json");

        // 无缝迁移旧版 %LocalAppData%\FocusCurtain\settings.json 配置，保留用户自定义色卡与白名单
        string legacyPath = Path.Combine(localAppData, "FocusCurtain", "settings.json");
        try
        {
            if (!File.Exists(SettingsFilePath) && File.Exists(legacyPath))
            {
                Directory.CreateDirectory(haloDir);
                File.Copy(legacyPath, SettingsFilePath, overwrite: false);
            }
        }
        catch
        {
            // 迁移失败时不阻塞正常启动
        }
    }

    public AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsFilePath))
            {
                string json = File.ReadAllText(SettingsFilePath);
                AppSettings? loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                if (loaded != null)
                {
                    loaded.Sanitize();
                    return loaded;
                }
            }
        }
        catch
        {
            // 配置文件损坏或不可读时安全回退默认配置
        }

        var defaults = new AppSettings();
        defaults.Sanitize();
        return defaults;
    }

    /// <summary>
    /// 300ms 防抖保存（用于暗度滑块拖动、滚轮无极调光等高频操作，避免频繁磁盘 IO）
    /// </summary>
    public void SaveDebounced(AppSettings settings, int delayMs = 300)
    {
        lock (_syncLock)
        {
            if (_disposed) return;
            _pendingSettings = settings;
            if (_debounceTimer == null)
            {
                _debounceTimer = new System.Threading.Timer(OnDebounceElapsed, null, delayMs, Timeout.Infinite);
            }
            else
            {
                _debounceTimer.Change(delayMs, Timeout.Infinite);
            }
        }
    }

    /// <summary>
    /// 立即原子落盘并取消任何待执行的防抖写入
    /// </summary>
    public void Save(AppSettings settings)
    {
        lock (_syncLock)
        {
            _debounceTimer?.Change(Timeout.Infinite, Timeout.Infinite);
            _pendingSettings = null;
            WriteToDisk(settings);
        }
    }

    /// <summary>
    /// 导出配置到指定 JSON 文件
    /// </summary>
    public void ExportTo(string filePath, AppSettings settings)
    {
        settings.Sanitize();
        string json = JsonSerializer.Serialize(settings, JsonOptions);
        File.WriteAllText(filePath, json);
    }

    /// <summary>
    /// 从指定 JSON 文件导入配置（解析失败返回 null）
    /// </summary>
    public AppSettings? ImportFrom(string filePath)
    {
        try
        {
            if (!File.Exists(filePath)) return null;
            string json = File.ReadAllText(filePath);
            AppSettings? loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
            if (loaded == null) return null;
            loaded.Sanitize();
            return loaded;
        }
        catch
        {
            return null;
        }
    }

    private void OnDebounceElapsed(object? state)
    {
        lock (_syncLock)
        {
            if (_disposed || _pendingSettings == null) return;
            AppSettings target = _pendingSettings;
            _pendingSettings = null;
            WriteToDisk(target);
        }
    }

    private void WriteToDisk(AppSettings settings)
    {
        try
        {
            settings.Sanitize();
            string? dir = Path.GetDirectoryName(SettingsFilePath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string json = JsonSerializer.Serialize(settings, JsonOptions);
            string tempPath = SettingsFilePath + ".tmp";
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, SettingsFilePath, overwrite: true);
        }
        catch
        {
            // 避免因磁盘只读或临时占用导致主流程中断
        }
    }

    public void Dispose()
    {
        lock (_syncLock)
        {
            if (_disposed) return;
            _disposed = true;
            if (_pendingSettings != null)
            {
                WriteToDisk(_pendingSettings);
                _pendingSettings = null;
            }
            _debounceTimer?.Dispose();
            _debounceTimer = null;
        }
    }
}
