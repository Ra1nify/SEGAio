using SEGAio.Core.Ini;
using SEGAio.Models;

namespace SEGAio.Core.Services;

/// <summary>Revealer 匹配结果：variety（小写种类 id）、family、minor（IO dll 口味名）。</summary>
public sealed record MinorMatch(string Variety, string Family, string Minor);

/// <summary>
/// 根据项目 segatools.ini 中 IO dll 的 path64/path32/path 猜测 Revealer 的
/// minor 口味（C# 移植版，与 Flutter 版 minor_match.dart 语义一致）。
/// 依赖 IniReader（SEGAio.Core.Ini）：LoadAsync(projectPath) -> IniFile?，
/// IniFile.Section(name)、section.Values 字典。
/// </summary>
public static class MinorMatcher
{
    private static readonly Dictionary<string, string> FamilyOf = new()
    {
        ["chusan"] = "Chusan",
        ["chuni"] = "Chusan",
        ["mu3"] = "Mu3",
        ["mai2"] = "Mai2",
    };

    private static readonly Dictionary<string, string> SectionOf = new()
    {
        ["chusan"] = "chuniio",
        ["chuni"] = "chuniio",
        ["mu3"] = "mu3io",
        ["mai2"] = "mai2io",
    };

    public static async Task<MinorMatch?> MatchForProjectAsync(
        Project project, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var variety = project.Type.Trim().ToLowerInvariant();
        if (!FamilyOf.TryGetValue(variety, out var family) ||
            !SectionOf.TryGetValue(variety, out var sectionName))
            return null;

        var ini = await IniReader.LoadAsync(project.Path, ct);
        var section = ini?.Section(sectionName);
        if (section is null) return null;

        string? candidate = null;
        foreach (var key in new[] { "path64", "path32", "path" })
        {
            // 与 Dart 版 _valueFor 一致：先直查 Values，查不到再大小写不敏感扫描
            string? value = null;
            if (section.Values.TryGetValue(key, out var direct))
            {
                value = direct;
            }
            else
            {
                foreach (var entry in section.Values)
                {
                    if (string.Equals(entry.Key, key, StringComparison.OrdinalIgnoreCase))
                    {
                        value = entry.Value;
                        break;
                    }
                }
            }
            if (!string.IsNullOrWhiteSpace(value))
            {
                candidate = value.Trim();
                break;
            }
        }
        if (candidate is null) return null;

        var raw = candidate.Trim();
        if (raw.Length >= 2 && raw.StartsWith('"') && raw.EndsWith('"'))
        {
            raw = raw[1..^1];
        }
        var baseName = raw.Replace('\\', '/').Split('/').Last().ToLowerInvariant();
        if (baseName.Length == 0) return null;

        var minor = MatchMinor(baseName, variety);
        return minor is null ? null : new MinorMatch(variety, family, minor);
    }

    private static string? MatchMinor(string baseName, string variety)
    {
        if (baseName.Contains("rustnithm", StringComparison.Ordinal)) return "Rustnithm";
        if (baseName.Contains("laverita_v2", StringComparison.Ordinal)) return "LaveritaV2";
        if (baseName.Contains("laverita", StringComparison.Ordinal))
        {
            return variety == "chuni" ? "LaveritaV2" : "LaveritaV3";
        }
        if (baseName.Contains("tasoller_plus", StringComparison.Ordinal) ||
            baseName.Contains("tasollerplus", StringComparison.Ordinal))
            return "TasollerPlus";
        if (baseName.Contains("tasoller_v1", StringComparison.Ordinal)) return "TasollerV1";
        if (baseName.Contains("tasoller_v2", StringComparison.Ordinal)) return "TasollerV2";
        if (baseName.Contains("tasoller", StringComparison.Ordinal)) return "TasollerV2";
        if (baseName.Contains("yubideck", StringComparison.Ordinal)) return "Yubideck";
        if (baseName.Contains("yuangeki", StringComparison.Ordinal)) return "Yuangeki";
        // maitroller must be checked before ontroller so it is never swallowed by a later check.
        if (baseName.Contains("maitroller", StringComparison.Ordinal)) return "Maitroller";
        if (baseName.Contains("ontroller", StringComparison.Ordinal)) return "Ontroller";
        if (baseName.Contains("adx", StringComparison.Ordinal)) return "ADX";
        if (baseName.Contains("ndx", StringComparison.Ordinal)) return "NDX";
        return null;
    }
}
