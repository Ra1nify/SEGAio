using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SEGAio.Core.Services;

/// <summary>chuniio-rs 的一个 windows 资产（release tag + 资产名 + 下载 URL）。</summary>
public sealed record ChuniioRsAsset(string Tag, string AssetName, string Url);

/// <summary>
/// chuniio-rs 更新器（C# 移植版，与 Flutter 版 chuniio_rs_updater.dart 语义一致）：
/// 从 Gitea releases API 选取 windows 资产，curl 下载解压到
/// {dataDir}/chuniio-rs/{tag}/{chusan|chuni}/，tag 写入同级 version.txt。
/// </summary>
public static class ChuniioRsUpdater
{
    private const string ReleasesApiUrl =
        "https://gitea.tendokyu.moe/api/v1/repos/beerpsi/chuniio-rs/releases?limit=10";

    private static readonly HttpClient Http = new();

    static ChuniioRsUpdater()
    {
        Http.DefaultRequestHeaders.UserAgent.ParseAdd("SEGAio");
    }

    /// <summary>
    /// 纯函数：从单个 release 中选出目标 windows 资产。
    ///
    /// 必须排除含 `-linux-` 的资产；资产名形如
    /// `chuniio-rs-chusan-v0.1.6.zip` / `chuniio-rs-chuni-v0.1.6.zip`。
    /// </summary>
    public static ChuniioRsAsset? PickAsset(JsonElement release, bool isChusan)
    {
        if (release.ValueKind != JsonValueKind.Object) return null;
        var prefix = isChusan ? "chuniio-rs-chusan-" : "chuniio-rs-chuni-";
        var tag = GetStringProperty(release, "tag_name") ?? "";
        if (!release.TryGetProperty("assets", out var assets) ||
            assets.ValueKind != JsonValueKind.Array)
            return null;
        foreach (var a in assets.EnumerateArray())
        {
            if (a.ValueKind != JsonValueKind.Object) continue;
            var name = GetStringProperty(a, "name");
            var url = GetStringProperty(a, "browser_download_url");
            if (name is null || url is null) continue;
            if (!name.StartsWith(prefix, StringComparison.Ordinal)) continue;
            if (!name.EndsWith(".zip", StringComparison.Ordinal)) continue;
            if (name.Contains("-linux-", StringComparison.Ordinal)) continue;
            return new ChuniioRsAsset(tag, name, url);
        }
        return null;
    }

    /// <summary>GET releases API（倒序），返回第一个含目标资产的 release。</summary>
    public static async Task<ChuniioRsAsset?> FetchLatestAsync(
        bool isChusan, CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, ReleasesApiUrl);
        request.Headers.TryAddWithoutValidation("Accept", "application/json");
        using var response = await Http.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if ((int)response.StatusCode != 200)
        {
            throw new Exception(
                $"chuniio-rs releases API failed: HTTP {(int)response.StatusCode}");
        }
        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Array)
        {
            throw new Exception("chuniio-rs releases API: unexpected response");
        }
        foreach (var r in root.EnumerateArray())
        {
            if (r.ValueKind != JsonValueKind.Object) continue;
            var asset = PickAsset(r, isChusan);
            if (asset is not null) return asset;
        }
        return null;
    }

    /// <summary>
    /// 用 curl 下载资产 zip 并解压到
    /// `{dataDir}/chuniio-rs/{tag}/{chusan|chuni}/`（已存在文件覆盖），
    /// tag 写入 `{dataDir}/chuniio-rs/version.txt`，返回解压目录。
    /// 临时目录在 finally 中清理（与 Dart 版一致）。
    /// </summary>
    public static async Task<string> DownloadAndExtractAsync(
        ChuniioRsAsset asset, string dataDir, bool isChusan,
        IProgress<int>? progress, CancellationToken ct = default)
    {
        var flavor = isChusan ? "chusan" : "chuni";
        var tempDir = Path.Combine(
            Path.GetTempPath(), $"segaio_chuniio_rs_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}");
        Directory.CreateDirectory(tempDir);
        var zipPath = Path.Combine(tempDir, asset.AssetName);

        try
        {
            progress?.Report(0);
            await RunCurlAsync(
                ["-L", "--progress-bar", "-o", zipPath, asset.Url],
                tempDir, progress, ct);
            progress?.Report(100);

            var root = Path.Combine(dataDir, "chuniio-rs");
            var destDir = Path.Combine(root, asset.Tag, flavor);
            Directory.CreateDirectory(destDir);
            var destRoot = Path.GetFullPath(destDir);

            using var archive = ZipFile.OpenRead(zipPath);
            foreach (var entry in archive.Entries)
            {
                if (entry.Name.Length == 0) continue; // 目录条目
                var outFile = Path.GetFullPath(Path.Combine(
                    destDir, entry.FullName.Replace('/', Path.DirectorySeparatorChar)));
                // 防 zip-slip：拒绝解压到目标目录之外的条目
                if (!outFile.StartsWith(destRoot, StringComparison.OrdinalIgnoreCase))
                    continue;
                Directory.CreateDirectory(Path.GetDirectoryName(outFile)!);
                await using var entryStream = entry.Open();
                await using var outStream = new FileStream(
                    outFile, FileMode.Create, FileAccess.Write, FileShare.None,
                    bufferSize: 81920, useAsync: true);
                await entryStream.CopyToAsync(outStream, ct);
            }

            Directory.CreateDirectory(root);
            await File.WriteAllTextAsync(Path.Combine(root, "version.txt"), asset.Tag, ct);
            return destDir;
        }
        finally
        {
            TryDeleteDir(tempDir);
        }
    }

    /// <summary>
    /// 检查 chusan 口味是否有更新：当前版本 vs 最新 release tag。
    /// 抓取失败时吞掉异常，返回 (current, null, false)。
    /// </summary>
    public static async Task<(string? Current, string? Latest, bool HasUpdate)>
        CheckUpdateAsync(string dataDir, CancellationToken ct = default)
    {
        string? current;
        try
        {
            current = await SavedVersionAsync(dataDir);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return (null, null, false);
        }
        try
        {
            var asset = await FetchLatestAsync(isChusan: true, ct);
            var latest = asset?.Tag;
            var hasUpdate = current is not null && latest is not null && current != latest;
            return (current, latest, hasUpdate);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return (current, null, false);
        }
    }

    /// <summary>读取已下载版本（version.txt），不存在返回 null。</summary>
    public static async Task<string?> SavedVersionAsync(string dataDir)
    {
        var file = Path.Combine(dataDir, "chuniio-rs", "version.txt");
        if (!File.Exists(file)) return null;
        var v = (await File.ReadAllTextAsync(file)).Trim();
        return v.Length == 0 ? null : v;
    }

    /// <summary>列出 [flavorDir] 下的 .dll 文件（按名排序，返回全路径）；目录不存在返回空。</summary>
    public static List<string> ListDlls(string flavorDir)
    {
        if (!Directory.Exists(flavorDir)) return [];
        return Directory.GetFiles(flavorDir)
            .Where(f => f.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
            .OrderBy(f => Path.GetFileName(f), StringComparer.Ordinal)
            .ToList();
    }

    private static string? GetStringProperty(JsonElement obj, string property)
    {
        if (obj.ValueKind != JsonValueKind.Object) return null;
        if (!obj.TryGetProperty(property, out var el)) return null;
        return el.ValueKind == JsonValueKind.String ? el.GetString() : null;
    }

    /// <summary>
    /// 以 curl 进程下载：stderr 的 --progress-bar 输出解析为百分比回报，
    /// stdout 完整读回并丢弃（保持管道不阻塞）。
    /// </summary>
    private static async Task RunCurlAsync(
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
                // 进程可能刚退出，忽略
            }
        });

        var stdoutTask = proc.StandardOutput.ReadToEndAsync(ct);
        var stderrTask = ReadProgressAsync(proc.StandardError, progress, ct);

        await proc.WaitForExitAsync(ct);
        await stderrTask;
        await stdoutTask;

        if (proc.ExitCode != 0) throw new Exception($"curl exit code: {proc.ExitCode}");
    }

    /// <summary>
    /// 逐块读 stderr，按 \r/\n 切分后用正则提取 `--progress-bar` 的百分比
    /// （格式如 "############################# 45.0%\r"）。未被切分完的
    /// 尾段留在 leftover 里等下一块，避免百分比被块边界截断。
    /// </summary>
    private static async Task ReadProgressAsync(
        StreamReader reader, IProgress<int>? progress, CancellationToken ct)
    {
        if (progress is null)
        {
            // 仍须读完，避免管道写满阻塞 curl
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

    private static void TryDeleteDir(string dir)
    {
        try
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
        catch
        {
            // 清理失败忽略（与 Dart 版一致）
        }
    }
}
