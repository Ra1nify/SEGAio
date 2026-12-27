using System.Text.RegularExpressions;

namespace SEGAio.Core.Ini;

public sealed class IniSection
{
    public required string Name { get; init; }

    public required IReadOnlyDictionary<string, string> Values { get; init; }

    public IReadOnlyDictionary<string, string> Commented { get; init; } =
        new Dictionary<string, string>();

    public bool GetBool(string key, bool fallback = false)
    {
        if (!Values.TryGetValue(key, out var v)) return fallback;
        return v == "1";
    }

    public int GetInt(string key, int fallback = 0)
    {
        if (!Values.TryGetValue(key, out var v)) return fallback;
        var t = v.Trim();
        var rest = t;
        var neg = false;
        if (rest.StartsWith('+')) rest = rest.Substring(1);
        else if (rest.StartsWith('-')) { neg = true; rest = rest.Substring(1); }
        if (rest.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            var hex = rest.Substring(2);
            if (hex.Length == 0) return fallback;
            var limit = neg ? 2147483648UL : 2147483647UL;
            ulong mag = 0;
            foreach (var c in hex)
            {
                int digit;
                if (c >= '0' && c <= '9') digit = c - '0';
                else if (c >= 'a' && c <= 'f') digit = c - 'a' + 10;
                else if (c >= 'A' && c <= 'F') digit = c - 'A' + 10;
                else return fallback;
                mag = mag * 16 + (ulong)digit;
                if (mag > limit) return fallback;
            }
            return neg ? (mag == 2147483648UL ? int.MinValue : -(int)mag) : (int)mag;
        }
        return int.TryParse(t, out var n) ? n : fallback;
    }

    public string GetString(string key, string fallback = "") =>
        Values.TryGetValue(key, out var v) ? v : fallback;

    public string? RawGet(string key) =>
        Values.TryGetValue(key, out var v) ? v
        : Commented.TryGetValue(key, out var c) ? c
        : null;

    public bool IsCommented(string key) =>
        !Values.ContainsKey(key) && Commented.ContainsKey(key);

    public string RawGetOrDefault(string key, string fallback = "") =>
        RawGet(key) ?? fallback;
}

public sealed class IniFile
{
    public required IReadOnlyList<IniSection> Sections { get; init; }

    public IniSection? Section(string name)
    {
        foreach (var s in Sections)
        {
            if (string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase))
                return s;
        }
        return null;
    }
}

public static class IniReader
{
    private sealed record CacheEntry(long MtimeMs, IniFile File);

    private static readonly Dictionary<string, CacheEntry> Cache = new();
    private static readonly object CacheLock = new();

    private static readonly Regex CommentedRe = new(
        @"^;\s*([A-Za-z][A-Za-z0-9_]*)\s*=\s*(.*)$",
        RegexOptions.Compiled);

    private static string CacheKey(string path)
    {
        var key = Path.GetFullPath(path);
        if (OperatingSystem.IsWindows()) key = key.ToLowerInvariant();
        return key;
    }

    public static void Invalidate(string filePath)
    {
        var key = CacheKey(filePath);
        lock (CacheLock) Cache.Remove(key);
    }

    /// <summary>
    /// </summary>
    public static bool? PeekIsCommented(string projectPath, string section, string key)
    {
        CacheEntry? entry;
        lock (CacheLock)
        {
            Cache.TryGetValue(CacheKey(Path.Combine(projectPath, "segatools.ini")), out entry);
        }
        if (entry == null) return null;
        var sec = entry.File.Section(section);
        if (sec == null) return null;
        return sec.IsCommented(key);
    }

    public static Task<IniFile?> LoadAsync(string projectPath, CancellationToken ct = default) =>
        LoadFileAsync(Path.Combine(projectPath, "segatools.ini"), ct);

    public static async Task<IniFile?> LoadFileAsync(string filePath, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        try
        {
            var key = CacheKey(filePath);
            if (!File.Exists(filePath))
            {
                lock (CacheLock) Cache.Remove(key);
                return null;
            }
            var mtimeMs = File.GetLastWriteTimeUtc(filePath).Ticks / TimeSpan.TicksPerMillisecond;
            lock (CacheLock)
            {
                if (Cache.TryGetValue(key, out var hit) && hit.MtimeMs == mtimeMs)
                    return hit.File;
            }
            var lines = await File.ReadAllLinesAsync(filePath, ct);
            var parsed = Parse(lines);
            lock (CacheLock) Cache[key] = new CacheEntry(mtimeMs, parsed);
            return parsed;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return null;
        }
    }

    public static IniFile ParseString(string content) => Parse(content.Split('\n'));

    private static IniFile Parse(IReadOnlyList<string> lines)
    {
        var sections = new List<IniSection>();
        var currentName = "";
        var currentValues = new Dictionary<string, string>();
        var currentCommented = new Dictionary<string, string>();

        foreach (var line in lines)
        {
            var t = line.Trim();
            if (t.Length == 0 || t.StartsWith('#')) continue;
            if (t.StartsWith(';'))
            {
                var m = CommentedRe.Match(t);
                if (m.Success && currentName.Length > 0)
                {
                    currentCommented[m.Groups[1].Value.Trim()] = m.Groups[2].Value.Trim();
                }
                continue;
            }
            if (t.StartsWith('[') && t.EndsWith(']'))
            {
                if (currentName.Length > 0)
                {
                    sections.Add(new IniSection
                    {
                        Name = currentName,
                        Values = new Dictionary<string, string>(currentValues),
                        Commented = new Dictionary<string, string>(currentCommented),
                    });
                }
                currentName = t.Substring(1, t.Length - 2);
                currentValues = new Dictionary<string, string>();
                currentCommented = new Dictionary<string, string>();
                continue;
            }
            var eq = t.IndexOf('=');
            if (eq < 0) continue;
            var k = t.Substring(0, eq).Trim();
            var v = t.Substring(eq + 1).Trim();
            currentValues[k] = v;
        }
        if (currentName.Length > 0)
        {
            sections.Add(new IniSection
            {
                Name = currentName,
                Values = new Dictionary<string, string>(currentValues),
                Commented = new Dictionary<string, string>(currentCommented),
            });
        }
        return new IniFile { Sections = sections };
    }
}
