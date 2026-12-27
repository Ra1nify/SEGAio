using System.Text.Json;
using System.Text.Json.Nodes;

namespace SEGAio.Models;

public enum AppThemeMode
{
    System,
    Light,
    Dark,
}

public enum WindowMaterial
{
    Acrylic,
    Mica,
    Tabbed,
}

/// <summary>
/// settings.json 统一读写：内存缓存（按 dataDir）、保存时与原始 JSON 合并
/// （未知键不丢），segatoolsVersion/segatoolsTag 与主题/语言/启动行为同表。
/// </summary>
public sealed class AppSettings
{
    private static readonly Dictionary<string, AppSettings> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Lock CacheLock = new();

    private JsonObject _raw = new();

    public AppThemeMode ThemeMode { get; set; } = AppThemeMode.System;
    public WindowMaterial WindowMaterial { get; set; } = WindowMaterial.Mica;
    public string Language { get; set; } = "zh";
    public string? SegatoolsVersion { get; set; }
    public string? SegatoolsTag { get; set; }
    public bool SilentLaunch { get; set; }
    public bool AutoRevealer { get; set; }

    public static void InvalidateCache()
    {
        lock (CacheLock) Cache.Clear();
    }

    public static async Task<AppSettings> LoadAsync(string dataDir, CancellationToken ct = default)
    {
        var key = Path.GetFullPath(dataDir);
        lock (CacheLock)
        {
            if (Cache.TryGetValue(key, out var cached)) return cached;
        }

        var settings = await LoadFromDiskAsync(dataDir, ct);
        lock (CacheLock) Cache[key] = settings;
        return settings;
    }

    private static async Task<AppSettings> LoadFromDiskAsync(string dataDir, CancellationToken ct)
    {
        var settings = new AppSettings();
        var file = Path.Combine(dataDir, "settings.json");
        try
        {
            if (!File.Exists(file)) return settings;
            var text = await File.ReadAllTextAsync(file, ct);
            if (JsonNode.Parse(text) is not JsonObject raw) return settings;
            settings._raw = raw;

            if (raw["themeMode"]?.GetValue<string>() is { } tm)
            {
                settings.ThemeMode = tm switch
                {
                    "light" => AppThemeMode.Light,
                    "dark" => AppThemeMode.Dark,
                    _ => AppThemeMode.System,
                };
            }
            if (raw["windowEffect"]?.GetValue<string>() is { } we)
            {
                settings.WindowMaterial = we switch
                {
                    "acrylic" => WindowMaterial.Acrylic,
                    "tabbed" => WindowMaterial.Tabbed,
                    _ => WindowMaterial.Mica,
                };
            }
            if (raw["language"]?.GetValue<string>() is { Length: > 0 } lang)
            {
                settings.Language = lang;
            }
            settings.SegatoolsVersion = raw["segatoolsVersion"]?.GetValue<string>();
            settings.SegatoolsTag = raw["segatoolsTag"]?.GetValue<string>();
            settings.SilentLaunch = raw["silentLaunch"]?.GetValue<bool>() ?? false;
            settings.AutoRevealer = raw["autoRevealer"]?.GetValue<bool>() ?? false;
        }
        catch
        {
            // 读不到/坏 JSON 时用默认值（与 Dart 版一致）
        }
        return settings;
    }

    public async Task SaveAsync(string dataDir, CancellationToken ct = default)
    {
        Directory.CreateDirectory(dataDir);
        // 原始 map 与当前文件取并集后覆盖已知键，未知键不丢（防三方写冲突丢键）
        var merged = _raw.DeepClone() as JsonObject ?? new JsonObject();
        var file = Path.Combine(dataDir, "settings.json");
        try
        {
            if (File.Exists(file) && JsonNode.Parse(await File.ReadAllTextAsync(file, ct)) is JsonObject onDisk)
            {
                foreach (var (k, v) in onDisk)
                {
                    if (!merged.ContainsKey(k)) merged[k] = v?.DeepClone();
                }
            }
        }
        catch
        {
            // 合并失败不阻塞保存
        }

        merged["themeMode"] = ThemeMode.ToString().ToLowerInvariant();
        merged["windowEffect"] = WindowMaterial switch
        {
            WindowMaterial.Acrylic => "acrylic",
            WindowMaterial.Tabbed => "tabbed",
            _ => "mica",
        };
        merged["language"] = Language;
        merged["silentLaunch"] = SilentLaunch;
        merged["autoRevealer"] = AutoRevealer;
        if (SegatoolsVersion is { } sv) merged["segatoolsVersion"] = sv;
        else merged.Remove("segatoolsVersion");
        if (SegatoolsTag is { } st) merged["segatoolsTag"] = st;

        _raw = merged;
        await File.WriteAllTextAsync(file, merged.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), ct);

        lock (CacheLock) Cache[Path.GetFullPath(dataDir)] = this;
    }

    public static async Task<string?> SavedSegatoolsVersionAsync(string dataDir, CancellationToken ct = default) =>
        (await LoadAsync(dataDir, ct)).SegatoolsVersion;

    public static async Task SetSegatoolsVersionAsync(string dataDir, string? version, CancellationToken ct = default)
    {
        var settings = await LoadAsync(dataDir, ct);
        settings.SegatoolsVersion = version;
        await settings.SaveAsync(dataDir, ct);
    }
}
