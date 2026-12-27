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
/// segatools 更新器（C# 移植版，与 Flutter 版 segatools_updater.dart 语义一致）：
/// 在线下载仍走 curl 进程（--progress-bar + -w %{url_effective}），
/// 本地更新走传入的 zip；两者共用 _processZip 等价校验流程：
/// ① digest 核对（仅在线）→ ② README 存在 → ③ 种类 zip 齐全 →
/// ④ chusan 内层含 segatools.ini → ⑤ 版本号（README → url tag → API tag）。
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

    /// <summary>读取已保存的版本号（从 settings.json）。</summary>
    public static Task<string?> SavedVersionAsync(string dataDir) =>
        AppSettings.SavedSegatoolsVersionAsync(dataDir);

    /// <summary>
    /// 查询 Gitea 上最新一条 release 里 segatools.zip 资产的 tag 与 sha256
    /// digest（API 资产对象带 digest 字段时才有）。任何失败都返回 null，
    /// 调用方据此降级为结构校验，不依赖此结果成败。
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
    /// 静默查询最新 release 的 tag（供状态栏检查用）。
    /// 网络异常 / 非 200 / 响应结构不对时返回 null，不抛异常。
    /// </summary>
    public static async Task<string?> FetchLatestTagAsync(CancellationToken ct = default) =>
        (await FetchLatestAssetAsync(ct))?.Tag;

    /// <summary>在线更新；[progress] 回报 0-100。</summary>
    public static async Task<string?> OnlineUpdateAsync(
        string dataDir, IProgress<int>? progress, CancellationToken ct = default)
    {
        var tempDir = CreateTempDir();
        var zipPath = Path.Combine(tempDir, "segatools.zip");

        // 下载前先取最新 release 的 tag/digest（best-effort，取不到不阻塞下载）
        var latestAsset = await FetchLatestAssetAsync(ct);

        // curl --progress-bar 原生输出百分比
        // -w %{url_effective} 在重定向后输出最终下载 URL（latest 将被替换为 tag）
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

        // 校验（stdout 中的 url_effective 供 ProcessZip 成功时提取 tag；
        // digest 仅在线路径有，本地更新没有可核对的期望值）
        return await ProcessZipAsync(
            zipPath, tempDir, dataDir,
            urlEffective: stdoutText,
            expectedSha256: latestAsset?.Sha256,
            fallbackTag: latestAsset?.Tag,
            ct);
    }

    /// <summary>本地更新 —— 传入 zip 文件路径。</summary>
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

    /// <summary>重置 —— 清除 settings.json 中的版本记录。</summary>
    public static Task ResetAsync(string dataDir) =>
        AppSettings.SetSegatoolsVersionAsync(dataDir, null);

    /// <summary>
    /// 从 {dataDir}/segatools.zip 中读取 varieties 对应的 segatools.ini 模板内容。
    /// </summary>
    public static Task<string?> GetTemplateIniAsync(string dataDir, string variety)
    {
        try
        {
            var zipPath = Path.Combine(dataDir, "segatools.zip");
            if (!File.Exists(zipPath)) return Task.FromResult<string?>(null);
            using var outer = ZipFile.OpenRead(zipPath);
            // 外层找到 {variety}.zip
            var innerEntry = outer.Entries.FirstOrDefault(
                e => e.FullName == $"{variety}.zip" && e.Name.Length > 0);
            if (innerEntry is null) return Task.FromResult<string?>(null);
            var innerBytes = ReadEntryBytes(innerEntry);
            using var ms = new MemoryStream(innerBytes);
            using var inner = new ZipArchive(ms, ZipArchiveMode.Read);
            // 内层找 segatools.ini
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
            // 与 Dart 版一致：任何失败都返回 null
        }
        return Task.FromResult<string?>(null);
    }

    // ── 校验纯函数（与 Dart 版同名同语义） ──

    /// <summary>外层 zip 的顶层条目名集合（目录与文件同名视为一条）。</summary>
    public static HashSet<string> RootEntryNames(IEnumerable<string> entryNames) =>
        entryNames.Select(n => n.Split('/')[0]).ToHashSet();

    /// <summary>
    /// registry 中受支持种类在外层 zip 里缺失的种类 id 列表。
    /// 不再写死根条目总数：新增种类（多出 zip）不影响校验，种类下架时
    /// 从 registry 删除即自动收紧要求。
    /// </summary>
    public static List<string> MissingVarietyZips(HashSet<string> topLevel) =>
        [.. GameTypes.All
            .Where(gt => !topLevel.Contains($"{gt.Id}.zip"))
            .Select(gt => gt.Id)];

    /// <summary>从 README 内容提取版本号（`Version: `2026-12-21`` 等格式）。</summary>
    public static string? ExtractVersionFromReadme(string content)
    {
        var match = Regex.Match(content, "Version:\\s*['`\\x22]?(.+?)['`\\x22]?\\s*$",
            RegexOptions.Multiline);
        if (!match.Success) return null;
        var v = match.Groups[1].Value.Trim();
        return v.Length == 0 ? null : v;
    }

    /// <summary>
    /// 从 curl 的 url_effective 中提取 release tag（`.../download/&lt;tag&gt;/...`）。
    /// 未发生重定向时这里是字面量 `latest`，不能当版本号用，返回 null。
    /// </summary>
    public static string? ExtractTagFromUrl(string url)
    {
        var match = Regex.Match(url, @"/releases/download/([^/]+)/");
        if (!match.Success) return null;
        var tag = match.Groups[1].Value;
        return tag.Length == 0 || tag == "latest" ? null : tag;
    }

    /// <summary>
    /// 对已解码的外层 archive 做结构校验（②–⑤ 步）并返回版本号；不带
    /// sha256 核对（那步在 read bytes 后、解码前由 ProcessZip 完成）。
    /// </summary>
    public static string ValidateArchive(
        ZipArchive archive, string? urlEffective = null, string? fallbackTag = null)
    {
        // ② README 必须存在且可解码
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

        // ③ 受支持种类的内层 zip 必须齐全
        var missing = MissingVarietyZips(
            RootEntryNames(archive.Entries.Select(f => f.FullName)));
        if (missing.Count > 0)
        {
            throw new Exception(
                $"Invalid zip: missing variety archives: {string.Join(", ", missing)}");
        }

        // ④ 样本内层模板必须可提取
        if (!InnerHasTemplateIni(archive, "chusan"))
        {
            throw new Exception("Invalid zip: chusan.zip missing segatools.ini template");
        }

        // ⑤ 版本号：README → 重定向 tag → API tag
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

    // ── 内部 ──

    /// <summary>指定种类的内层 zip 是否可解且含 segatools.ini（模板链路冒烟检查）。</summary>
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
            // 与 Dart 版一致：解码失败视为无模板
        }
        return false;
    }

    /// <summary>
    /// 校验 zip 并持久化，返回版本号。
    ///
    /// 校验链（不写死条目总数）：① 在线时 sha256 与 Gitea API 资产 digest
    /// 核对；② 外层可解码且根目录有 README.md；③ registry 受支持种类的
    /// `{id}.zip` 齐全；④ 样本种类内层可解并含 segatools.ini 模板。
    /// 版本号来源：README 优先，其次下载重定向 tag、API tag 兜底。
    /// [urlEffective]/[fallbackTag] 仅在线更新传入；本地更新只有结构校验。
    /// 失败时清理临时目录（与 Dart 版一致，成功路径不清理）。
    /// </summary>
    private static async Task<string?> ProcessZipAsync(
        string zipPath, string tempDir, string dataDir,
        string? urlEffective = null, string? expectedSha256 = null,
        string? fallbackTag = null, CancellationToken ct = default)
    {
        try
        {
            // 读 zip
            var bytes = await File.ReadAllBytesAsync(zipPath, ct);

            // ① digest 核对（仅当 API 给出期望值时）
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

            // 通过校验 —— 归档到 data/
            Directory.CreateDirectory(dataDir);
            File.Copy(zipPath, Path.Combine(dataDir, "segatools.zip"), overwrite: true);
            await AppSettings.SetSegatoolsVersionAsync(dataDir, version, ct);

            // 记录 release tag（优先重定向 URL，其次 API 查询结果）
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
                    // 与 Dart 版一致：写 tag 失败不阻塞更新结果
                }
            }

            return version;
        }
        catch
        {
            // 清理 temp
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
    /// 以 curl 进程下载：stderr 的 --progress-bar 输出解析为百分比回报，
    /// stdout 完整读回（在线路径用它捕获 url_effective）。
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
                // 进程可能刚退出，忽略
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
            // 清理失败忽略（与 Dart 版一致）
        }
    }
}
