using System.Diagnostics;
using System.Text.RegularExpressions;

namespace SEGAio.Core.Ini;

/// <summary>
/// </summary>
public static class IniWriter
{
    public static async Task<bool> SaveAsync(
        string projectPath,
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> config,
        CancellationToken ct = default)
    {
        try
        {
            var filePath = Path.Combine(projectPath, "segatools.ini");
            var lines = File.Exists(filePath)
                ? (await File.ReadAllLinesAsync(filePath, ct)).ToList()
                : new List<string>();
            var merged = Apply(lines, config);
            await File.WriteAllTextAsync(
                filePath, $"{string.Join('\n', merged).TrimEnd()}\n", ct);
            IniReader.Invalidate(filePath);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Debug.WriteLine($"IniWriter save error: {ex}");
            return false;
        }
    }

    public static List<string> Apply(
        List<string> lines,
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> config)
    {
        var pending = new Dictionary<string, Dictionary<string, string>>();
        foreach (var e in config)
        {
            pending[e.Key.ToLowerInvariant()] = new Dictionary<string, string>(e.Value);
        }
        var seenSections = new HashSet<string>();
        var outLines = new List<string>();
        string? current = null;

        void FlushPending()
        {
            if (current == null) return;
            if (!pending.TryGetValue(current, out var items)) return;
            foreach (var e in items)
            {
                outLines.Add($"{e.Key}={e.Value}");
            }
            items.Clear();
        }

        var sectionRe = new Regex(@"^\[\s*([^\]]+?)\s*\]\s*$");
        var commentedRe = new Regex(@"^;\s*([A-Za-z][A-Za-z0-9_]*)\s*=");

        foreach (var line in lines)
        {
            var t = line.Trim();
            var secMatch = sectionRe.Match(t);
            if (secMatch.Success)
            {
                FlushPending();
                current = secMatch.Groups[1].Value.ToLowerInvariant();
                seenSections.Add(current);
                outLines.Add(line);
                continue;
            }

            var sec = current;
            if (sec != null
                && pending.TryGetValue(sec, out var secPending)
                && secPending.Count > 0)
            {
                string? key = null;
                if (t.StartsWith(';') || t.StartsWith('#'))
                {
                    var m = commentedRe.Match(t);
                    if (m.Success) key = m.Groups[1].Value;
                }
                else if (t.Contains('='))
                {
                    key = t.Split('=')[0].Trim();
                }
                if (key != null && secPending.TryGetValue(key, out var value))
                {
                    secPending.Remove(key);
                    outLines.Add($"{key}={value}");
                    continue;
                }
            }
            outLines.Add(line);
        }
        FlushPending();

        foreach (var e in config)
        {
            if (seenSections.Contains(e.Key.ToLowerInvariant()) || e.Value.Count == 0)
            {
                continue;
            }
            if (outLines.Count > 0 && outLines[^1].Length > 0) outLines.Add("");
            outLines.Add($"[{e.Key}]");
            foreach (var kv in e.Value)
            {
                outLines.Add($"{kv.Key}={kv.Value}");
            }
        }
        return outLines;
    }
}
