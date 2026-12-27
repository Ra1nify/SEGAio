using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using SEGAio.Models;

namespace SEGAio.Core.Services;

/// <summary>
/// </summary>
public static class SegatoolsUpdater
{
    private const string DownloadUrl =
        "https://gitea.tendokyu.moe/TeamTofuShop/segatools/releases/download/latest/segatools.zip";

    private const string ReleasesApiUrl =
        "https://gitea.tendokyu.moe/api/v1/repos/TeamTofuShop/segatools/releases?limit=1";

    private static readonly HttpClient Http = new();

    static SegatoolsUpdater()
    {
        Http.DefaultRequestHeaders.UserAgent.ParseAdd("SEGAio");
    }

    public static Task<string?> SavedVersionAsync(string dataDir) =>
        AppSettings.SavedSegatoolsVersionAsync(dataDir);

    /// <summary>
    /// </summary>
    private static async Task<(string Tag, string? Sha256)?> FetchLatestAssetAsync(
        CancellationToken ct = default)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, ReleasesApiUrl);
            request.Headers.TryAddWithoutValidation("Accept", "application/json");
            using var response = await Http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode) return null;
            var body = await response.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() == 0)
                return null;
            var first = root[0];
            if (first.ValueKind != JsonValueKind.Object) return null;
            if (!first.TryGetProperty("tag_name", out var tagEl) ||
                tagEl.ValueKind != JsonValueKind.String)
                return null;
            var tag = tagEl.GetString();
            if (string.IsNullOrEmpty(tag)) return null;

            string? sha256 = null;
            if (first.TryGetProperty("assets", out var assets) &&
                assets.ValueKind == JsonValueKind.Array)
            {
                foreach (var a in assets.EnumerateArray())
                {
                    if (a.ValueKind != JsonValueKind.Object) continue;
                    if (!a.TryGetProperty("name", out var nameEl) ||
                        nameEl.ValueKind != JsonValueKind.String ||
                        nameEl.GetString() != "segatools.zip")
                        continue;
                    if (a.TryGetProperty("digest", out var digestEl) &&
                        digestEl.ValueKind == JsonValueKind.String)
                    {
                        var digest = digestEl.GetString();
                        if (!string.IsNullOrEmpty(digest))
                        {
                            sha256 = digest.Contains(':')
                                ? digest.Split(':').Last().Trim().ToLowerInvariant()
                                : digest.Trim().ToLowerInvariant();
                        }
                    }
                    break;
                }
            }
            return (tag, sha256);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// </summary>
    public static async Task<string?> FetchLatestTagAsync(CancellationToken ct = default) =>
        (await FetchLatestAssetAsync(ct))?.Tag;

    public static async Task<string?> OnlineUpdateAsync(
        string dataDir, IProgress<int>? progress, CancellationToken ct = default)
    {
        var tempDir = CreateTempDir();
        var zipPath = Path.Combine(tempDir, "segatools.zip");

        var latestAsset = await FetchLatestAssetAsync(ct);

        progress?.Report(0);
        string stdoutText;
        try
        {
            stdoutText = await RunCurlAsync(
                ["-L", "--progress-bar", "-o", zipPath, "-w", "%{url_effective}", DownloadUrl],
                tempDir, progress, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            TryDeleteDir(tempDir);
            throw;
        }
        catch (Exception e)
        {
            TryDeleteDir(tempDir);
            throw new Exception($"Download failed: {e}");
        }

        return await ProcessZipAsync(
            zipPath, tempDir, dataDir,
            urlEffective: stdoutText,
            expectedSha256: latestAsset?.Sha256,
            fallbackTag: latestAsset?.Tag,
            ct);
    }

    public static async Task<string?> LocalUpdateAsync(
        string dataDir, string zipPath, CancellationToken ct = default)
    {
        var tempDir = CreateTempDir();
        var dest = Path.Combine(tempDir, "segatools.zip");
        try
        {
            File.Copy(zipPath, dest, overwrite: true);
        }
        catch
        {
            TryDeleteDir(tempDir);
            throw;
        }
        return await ProcessZipAsync(dest, tempDir, dataDir, ct: ct);
    }

    public static Task ResetAsync(string dataDir) =>
        AppSettings.SetSegatoolsVersionAsync(dataDir, null);

    /// <summary>
    /// </summary>
    public static Task<string?> GetTemplateIniAsync(string dataDir, string variety)
    {
        try
        {
            var zipPath = Path.Combine(dataDir, "segatools.zip");
            if (!File.Exists(zipPath)) return Task.FromResult<string?>(null);
            using var outer = ZipFile.OpenRead(zipPath);
            var innerEntry = outer.Entries.FirstOrDefault(
                e => e.FullName == $"{variety}.zip" && e.Name.Length > 0);
            if (innerEntry is null) return Task.FromResult<string?>(null);
            var innerBytes = ReadEntryBytes(innerEntry);
            using var ms = new MemoryStream(innerBytes);
            using var inner = new ZipArchive(ms, ZipArchiveMode.Read);
            foreach (var entry in inner.Entries)
            {
                if (entry.FullName == "segatools.ini" ||
                    entry.FullName.EndsWith("/segatools.ini", StringComparison.Ordinal))
                {
                    return Task.FromResult<string?>(ReadEntryText(entry));
                }
            }
        }
        catch
        {
        }
        return Task.FromResult<string?>(null);
    }


    public static HashSet<string> RootEntryNames(IEnumerable<string> entryNames) =>
        entryNames.Select(n => n.Split('/')[0]).ToHashSet();

    /// <summary>
    /// </summary>
    public static List<string> MissingVarietyZips(HashSet<string> topLevel) =>
        [.. GameTypes.All
            .Where(gt => !topLevel.Contains($"{gt.Id}.zip"))
            .Select(gt => gt.Id)];

    public static string? ExtractVersionFromReadme(string content)
    {
        var match = Regex.Match(content, "Version:\\s*['`\\x22]?(.+?)['`\\x22]?\\s*$",
            RegexOptions.Multiline);
        if (!match.Success) return null;
        var v = match.Groups[1].Value.Trim();
        return v.Length == 0 ? null : v;
    }

    /// <summary>
    /// </summary>
    public static string? ExtractTagFromUrl(string url)
    {
        var match = Regex.Match(url, @"/releases/download/([^/]+)/");
        if (!match.Success) return null;
        var tag = match.Groups[1].Value;
        return tag.Length == 0 || tag == "latest" ? null : tag;
    }

    /// <summary>
    /// </summary>
    public static string ValidateArchive(
        ZipArchive archive, string? urlEffective = null, string? fallbackTag = null)
    {
        ZipArchiveEntry? readme = null;
        foreach (var f in archive.Entries)
        {
            if (f.FullName == "README.md" ||
                f.FullName.EndsWith("/README.md", StringComparison.Ordinal))
            {
                readme = f;
                break;
            }
        }
        if (readme is null)
        {
            throw new Exception("Invalid zip: README.md missing");
        }

        var missing = MissingVarietyZips(
            RootEntryNames(archive.Entries.Select(f => f.FullName)));
        if (missing.Count > 0)
        {
            throw new Exception(
                $"Invalid zip: missing variety archives: {string.Join(", ", missing)}");
        }

        if (!InnerHasTemplateIni(archive, "chusan"))
        {
            throw new Exception("Invalid zip: chusan.zip missing segatools.ini template");
        }

        var version =
            ExtractVersionFromReadme(ReadEntryText(readme)) ??
            ExtractTagFromUrl(urlEffective ?? "") ??
            fallbackTag;
        if (string.IsNullOrEmpty(version))
        {
            throw new Exception("Could not determine segatools version (README/tag)");
        }
        return version;
    }


    private static bool InnerHasTemplateIni(ZipArchive archive, string variety)
    {
        try
        {
            foreach (var e in archive.Entries)
            {
                if (e.FullName == $"{variety}.zip" && e.Name.Length > 0)
                {
                    var innerBytes = ReadEntryBytes(e);
                    using var ms = new MemoryStream(innerBytes);
                    using var inner = new ZipArchive(ms, ZipArchiveMode.Read);
                    return inner.Entries.Any(ie =>
                        ie.FullName == "segatools.ini" ||
                        ie.FullName.EndsWith("/segatools.ini", StringComparison.Ordinal));
                }
            }
        }
        catch
        {
        }
        return false;
    }

    /// <summary>
    ///
    /// </summary>
    private static async Task<string?> ProcessZipAsync(
        string zipPath, string tempDir, string dataDir,
        string? urlEffective = null, string? expectedSha256 = null,
        string? fallbackTag = null, CancellationToken ct = default)
    {
        try
        {
            var bytes = await File.ReadAllBytesAsync(zipPath, ct);

            if (!string.IsNullOrEmpty(expectedSha256))
            {
                var actual = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
                if (!string.Equals(actual, expectedSha256, StringComparison.OrdinalIgnoreCase))
                {
                    throw new Exception(
                        $"sha256 mismatch (expected {expectedSha256}, got {actual})");
                }
            }

            string version;
            using (var ms = new MemoryStream(bytes))
            using (var archive = new ZipArchive(ms, ZipArchiveMode.Read))
            {
                version = ValidateArchive(
                    archive, urlEffective: urlEffective, fallbackTag: fallbackTag);
            }

            Directory.CreateDirectory(dataDir);
            File.Copy(zipPath, Path.Combine(dataDir, "segatools.zip"), overwrite: true);
            await AppSettings.SetSegatoolsVersionAsync(dataDir, version, ct);

            var tag = ExtractTagFromUrl(urlEffective ?? "") ?? fallbackTag;
            if (!string.IsNullOrEmpty(tag))
            {
                try
                {
                    var settings = await AppSettings.LoadAsync(dataDir, ct);
                    settings.SegatoolsTag = tag;
                    await settings.SaveAsync(dataDir, ct);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch
                {
                }
            }

            return version;
        }
        catch
        {
            TryDeleteDir(tempDir);
            throw;
        }
    }

    private static string ReadEntryText(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    private static byte[] ReadEntryBytes(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        return ms.ToArray();
    }

    /// <summary>
    /// </summary>
    private static async Task<string> RunCurlAsync(
        IReadOnlyList<string> args, string workingDir,
        IProgress<int>? progress, CancellationToken ct)
    {
        var psi = new ProcessStartInfo
        {
            FileName = "curl",
            WorkingDirectory = workingDir,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = false,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var arg in args) psi.ArgumentList.Add(arg);

        using var proc = new Process { StartInfo = psi };
        if (!proc.Start()) throw new Exception("could not start curl process");

        using var killRegistration = ct.Register(() =>
        {
            try
            {
                if (!proc.HasExited) proc.Kill(entireProcessTree: true);
            }
            catch
            {
            }
        });

        var stdoutTask = proc.StandardOutput.ReadToEndAsync(ct);
        var stderrTask = ReadProgressAsync(proc.StandardError, progress, ct);

        await proc.WaitForExitAsync(ct);
        await stderrTask;
        var stdoutText = await stdoutTask;

        if (proc.ExitCode != 0) throw new Exception($"curl exit code: {proc.ExitCode}");
        return stdoutText;
    }

    /// <summary>
    /// </summary>
    private static async Task ReadProgressAsync(
        StreamReader reader, IProgress<int>? progress, CancellationToken ct)
    {
        if (progress is null)
        {
            await reader.ReadToEndAsync(ct);
            return;
        }

        var buffer = new char[1024];
        var leftover = "";
        int read;
        while ((read = await reader.ReadAsync(buffer.AsMemory(0, buffer.Length), ct)) > 0)
        {
            var text = leftover + new string(buffer, 0, read);
            var parts = text.Split('\r', '\n');
            for (var i = 0; i < parts.Length - 1; i++)
            {
                ReportProgress(parts[i], progress);
            }
            leftover = parts[^1];
        }
        if (leftover.Length > 0) ReportProgress(leftover, progress);
    }

    private static void ReportProgress(string line, IProgress<int> progress)
    {
        var m = Regex.Match(line, @"(\d+(?:\.\d+)?)\s*%");
        if (!m.Success) return;
        if (double.TryParse(
                m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var pct))
        {
            progress.Report(Math.Clamp((int)Math.Round(pct), 0, 100));
        }
    }

    private static string CreateTempDir()
    {
        var dir = Path.Combine(
            Path.GetTempPath(), $"segaio_update_{DateTime.UtcNow.Ticks}");
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static void TryDeleteDir(string dir)
    {
        try
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
        catch
        {
        }
    }
}
