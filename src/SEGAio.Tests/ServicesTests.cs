using System.Text.Json;
using SEGAio.Core.Services;
using SEGAio.Models;

namespace SEGAio.Tests;

/// <summary>
/// Dart 测试平移：segatools_validation_test.dart 的 10 例纯函数用例
/// （不含 SEGAIO_TEMPLATES_DIR 真实分发 zip 例，该例依赖环境变量）、
/// chuniio_rs_updater_test.dart 的 pick 3 例、minor_match_test.dart 的 6 例。
/// 注意：missingVarietyZips 系列用例依赖 GameTypes.All 已由注册表填充；
/// All 为空时（集成前）这几例会失败，预期在集成阶段全量通过。
/// </summary>
public sealed class ServicesTests : IDisposable
{
    private readonly List<string> _tempDirs = [];

    public void Dispose()
    {
        foreach (var dir in _tempDirs)
        {
            try
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
            }
            catch
            {
                // 清理失败不阻塞测试结果
            }
        }
    }

    // ── SegatoolsUpdater.rootEntryNames ──

    [Fact]
    public void RootEntryNames_DedupesByFirstSegment()
    {
        var result = SegatoolsUpdater.RootEntryNames(
            ["chusan.zip", "chusan/segatools.ini", "mai2.zip", "README.md", "docs/readme.txt"]);
        var expected = new HashSet<string> { "chusan.zip", "chusan", "mai2.zip", "README.md", "docs" };
        Assert.True(expected.SetEquals(result),
            $"expected {{{string.Join(", ", expected)}}} got {{{string.Join(", ", result)}}}");
    }

    // ── SegatoolsUpdater.missingVarietyZips（不再写死根条目数） ──

    private static HashSet<string> AllVarietyZips() =>
        [.. GameTypes.All.Select(gt => $"{gt.Id}.zip"), "doc.zip", "README.md", "CHANGELOG.md"];

    [Fact]
    public void MissingVarietyZips_AllPresent_IsEmpty()
    {
        Assert.Empty(SegatoolsUpdater.MissingVarietyZips(AllVarietyZips()));
    }

    [Fact]
    public void MissingVarietyZips_ExtraUnknownZip_IsEmpty()
    {
        var names = AllVarietyZips();
        names.Add("somefuture.zip");
        Assert.Empty(SegatoolsUpdater.MissingVarietyZips(names));
    }

    [Fact]
    public void MissingVarietyZips_MissingChusan_ReportsChusan()
    {
        var names = AllVarietyZips();
        names.Remove("chusan.zip");
        Assert.Equal(["chusan"], SegatoolsUpdater.MissingVarietyZips(names));
    }

    [Fact]
    public void MissingVarietyZips_Hodzero_IsValidated()
    {
        Assert.Contains(GameTypes.All, gt => gt.Id == "hodzero");
        var names = AllVarietyZips();
        names.Remove("hodzero.zip");
        Assert.Equal(["hodzero"], SegatoolsUpdater.MissingVarietyZips(names));
    }

    // ── SegatoolsUpdater.extractVersionFromReadme ──

    [Fact]
    public void ExtractVersionFromReadme_DateVersion()
    {
        Assert.Equal("2026-12-21",
            SegatoolsUpdater.ExtractVersionFromReadme("# segatools\nVersion: `2026-12-21`\n"));
    }

    [Fact]
    public void ExtractVersionFromReadme_QuotedAndUnquoted()
    {
        Assert.Equal("v1.2.3",
            SegatoolsUpdater.ExtractVersionFromReadme("Version: \"v1.2.3\"\n"));
        Assert.Equal("2024.01",
            SegatoolsUpdater.ExtractVersionFromReadme("Version: 2024.01\n"));
    }

    [Fact]
    public void ExtractVersionFromReadme_NoVersionLine_IsNull()
    {
        Assert.Null(SegatoolsUpdater.ExtractVersionFromReadme("# readme\nnothing\n"));
    }

    // ── SegatoolsUpdater.extractTagFromUrl ──

    [Fact]
    public void ExtractTagFromUrl_FromRedirectUrl()
    {
        Assert.Equal("2026-12-21", SegatoolsUpdater.ExtractTagFromUrl(
            "https://gitea.tendokyu.moe/TeamTofuShop/segatools/releases/download/2026-12-21/segatools.zip"));
    }

    [Fact]
    public void ExtractTagFromUrl_LatestUrl_IsNull()
    {
        Assert.Null(SegatoolsUpdater.ExtractTagFromUrl(
            "https://gitea.tendokyu.moe/TeamTofuShop/segatools/releases/download/latest/segatools.zip"));
    }

    // ── ChuniioRsUpdater.pickAsset ──

    private static JsonElement ParseJson(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }

    private static string AssetJson(string name) =>
        $$"""{"name":"{{name}}","browser_download_url":"https://example.invalid/{{name}}"}""";

    private static JsonElement ReleaseWithAssets(params string[] assetNames) =>
        ParseJson("{\"tag_name\":\"v0.1.6\",\"assets\":[" +
                  string.Join(",", assetNames.Select(AssetJson)) + "]}");

    [Fact]
    public void PickAsset_Chusan_ExcludesLinuxPicksWindows()
    {
        var release = ReleaseWithAssets(
            "chuniio-rs-chusan-linux-v0.1.6.zip",
            "chuniio-rs-chusan-v0.1.6.zip",
            "chuniio-rs-chuni-linux-v0.1.6.zip",
            "chuniio-rs-chuni-v0.1.6.zip");

        var picked = ChuniioRsUpdater.PickAsset(release, isChusan: true);

        Assert.NotNull(picked);
        Assert.Equal("v0.1.6", picked.Tag);
        Assert.Equal("chuniio-rs-chusan-v0.1.6.zip", picked.AssetName);
        Assert.Equal("https://example.invalid/chuniio-rs-chusan-v0.1.6.zip", picked.Url);
    }

    [Fact]
    public void PickAsset_Chuni_PicksWindowsZip()
    {
        var release = ReleaseWithAssets(
            "chuniio-rs-chusan-linux-v0.1.6.zip",
            "chuniio-rs-chusan-v0.1.6.zip",
            "chuniio-rs-chuni-linux-v0.1.6.zip",
            "chuniio-rs-chuni-v0.1.6.zip");

        var picked = ChuniioRsUpdater.PickAsset(release, isChusan: false);

        Assert.NotNull(picked);
        Assert.Equal("chuniio-rs-chuni-v0.1.6.zip", picked.AssetName);
    }

    [Fact]
    public void PickAsset_NoMatch_IsNull()
    {
        var noMatch = ParseJson(
            "{\"tag_name\":\"v0.0.1\",\"assets\":[" +
            string.Join(",", new[]
            {
                AssetJson("chuniio-rs-chusan-linux-v0.0.1.zip"),
                AssetJson("something-else.zip"),
            }) + "]}");
        Assert.Null(ChuniioRsUpdater.PickAsset(noMatch, isChusan: true));
        Assert.Null(ChuniioRsUpdater.PickAsset(noMatch, isChusan: false));

        var noAssets = ParseJson("{\"tag_name\":\"v0.0.1\"}");
        Assert.Null(ChuniioRsUpdater.PickAsset(noAssets, isChusan: true));
    }

    // ── MinorMatcher.matchForProject ──

    private async Task<Project> ProjectWithIniAsync(string variety, string ini)
    {
        var dir = Path.Combine(Path.GetTempPath(), $"segaio_match_{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        _tempDirs.Add(dir);
        await File.WriteAllTextAsync(Path.Combine(dir, "segatools.ini"), ini);
        return new Project
        {
            Id = "test-id",
            Name = "Test Project",
            Path = dir,
            Type = variety,
            CreatedAt = "2026-01-01",
            SortIndex = 0,
            ErrState = 0,
        };
    }

    [Fact]
    public async Task MatchForProject_ChusanPath64TasollerV2()
    {
        var project = await ProjectWithIniAsync(
            "chusan",
            "[chuniio]\npath64=D:\\dlls\\chuniio_tasoller_v2_x64.dll\n");

        var match = await MinorMatcher.MatchForProjectAsync(project);

        Assert.NotNull(match);
        Assert.Equal("chusan", match.Variety);
        Assert.Equal("Chusan", match.Family);
        Assert.Equal("TasollerV2", match.Minor);
    }

    [Fact]
    public async Task MatchForProject_ChuniPathLaveritaV2()
    {
        var project = await ProjectWithIniAsync(
            "chuni",
            "[chuniio]\npath=D:\\dlls\\laverita_v2.dll\n");

        var match = await MinorMatcher.MatchForProjectAsync(project);

        Assert.NotNull(match);
        Assert.Equal("chuni", match.Variety);
        Assert.Equal("Chusan", match.Family);
        Assert.Equal("LaveritaV2", match.Minor);
    }

    [Fact]
    public async Task MatchForProject_Mu3PathYuangeki()
    {
        var project = await ProjectWithIniAsync(
            "mu3",
            "[mu3io]\npath=D:\\dlls\\mu3io_Yuangeki.dll\n");

        var match = await MinorMatcher.MatchForProjectAsync(project);

        Assert.NotNull(match);
        Assert.Equal("mu3", match.Variety);
        Assert.Equal("Mu3", match.Family);
        Assert.Equal("Yuangeki", match.Minor);
    }

    [Fact]
    public async Task MatchForProject_EmptyPath_IsNull()
    {
        var project = await ProjectWithIniAsync(
            "chusan",
            "[chuniio]\npath64=\npath32=\npath=\n");

        Assert.Null(await MinorMatcher.MatchForProjectAsync(project));
    }

    [Fact]
    public async Task MatchForProject_UnknownDll_IsNull()
    {
        var project = await ProjectWithIniAsync(
            "chusan",
            "[chuniio]\npath=D:\\dlls\\some_random.dll\n");

        Assert.Null(await MinorMatcher.MatchForProjectAsync(project));
    }

    [Fact]
    public async Task MatchForProject_Path64WinsOverPath32()
    {
        var project = await ProjectWithIniAsync(
            "chusan",
            "[chuniio]\n" +
            "path32=D:\\dlls\\chuniio_tasoller.dll\n" +
            "path64=D:\\dlls\\chuniio_laverita_v3_x64.dll\n");

        var match = await MinorMatcher.MatchForProjectAsync(project);

        Assert.NotNull(match);
        Assert.Equal("LaveritaV3", match.Minor);
    }
}
