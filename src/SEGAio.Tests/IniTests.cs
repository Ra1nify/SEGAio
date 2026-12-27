using SEGAio.Core.Ini;

namespace SEGAio.Tests;

/// <summary>平移自 Dart test/ini_reader_test.dart（注释行解析 6 例）。</summary>
public class IniReaderCommentTests
{
    [Fact]
    public void CommentedKeyValueGoesToCommentedMap()
    {
        var ini = IniReader.ParseString(
            "[chuniio]\n" +
            ";path=\n" +
            ";path32=\n" +
            ";path64=\n" +
            "\n" +
            "[slider]\n" +
            ";enable=1\n" +
            ";cell1=0x53\n" +
            ";cell2=0x53\n");

        var slider = ini.Section("slider")!;
        Assert.Equal("1", slider.Commented["enable"]);
        Assert.Equal("0x53", slider.Commented["cell1"]);
        Assert.True(slider.IsCommented("enable"));
        Assert.Equal("1", slider.RawGet("enable"));           // 注释值可读
        Assert.Null(slider.RawGet("cell32"));                  // 未出现的键
        Assert.False(slider.Values.ContainsKey("enable"));

        var chuniio = ini.Section("chuniio")!;
        Assert.Equal("", chuniio.Commented["path"]);
        Assert.Equal("", chuniio.RawGet("path"));
        Assert.True(chuniio.IsCommented("path"));
    }

    [Fact]
    public void ExplanatoryCommentsAreNotMisparsed()
    {
        var ini = IniReader.ParseString(
            "[vfs]\n" +
            "; Insert the path to the game AMFS directory here (contains ICF1 and ICF2)\n" +
            "amfs=\n" +
            "; 1 = Terminal (TM)\n" +
            "; 2 = Satellite (ST)\n");
        var vfs = ini.Section("vfs")!;
        Assert.Empty(vfs.Commented);
        Assert.Equal("", vfs.Values["amfs"]);
    }

    [Fact]
    public void ExplicitValueTakesPrecedenceOverCommented()
    {
        var ini = IniReader.ParseString(
            "[aime]\n" +
            "enable=1\n" +
            ";highBaud=1\n");
        var aime = ini.Section("aime")!;
        Assert.Equal("1", aime.Values["enable"]);
        Assert.Equal("1", aime.Commented["highBaud"]);
        Assert.Equal("1", aime.RawGet("highBaud"));
        Assert.True(aime.IsCommented("highBaud"));
    }

    [Fact]
    public void InlineCommentDoesNotPolluteValue()
    {
        var ini = IniReader.ParseString(
            "[io4]\n" +
            "left1=0x41  ; A\n" +
            "left2=0x53  ; S\n");
        var io4 = ini.Section("io4")!;
        Assert.Equal("0x41  ; A", io4.Values["left1"]); // 与 Dart 实现一致：整行解析
    }

    [Fact]
    public void SpacedKeysAreSupported()
    {
        var ini = IniReader.ParseString(
            "[dinput]\n" +
            "baseDamperFraction = 20\n" +
            "deadband = 20\n");
        var dinput = ini.Section("dinput")!;
        Assert.Equal(20, dinput.GetInt("baseDamperFraction", -1));
        Assert.Equal(20, dinput.GetInt("deadband", -1));
    }

    [Fact]
    public void RealChusanTemplateFragment()
    {
        var ini = IniReader.ParseString(
            "[aime]\n" +
            "enable=1\n" +
            "aimePath=DEVICE\\aime.txt\n" +
            ";highBaud=1\n" +
            "scan=0x0D\n" +
            "\n" +
            "[led]\n" +
            "cabLedOutputPipe=1\n" +
            ";serialPort=COM5\n" +
            ";serialBaud=921600\n" +
            "\n" +
            "[chuniio]\n" +
            ";path=\n" +
            ";path32=\n" +
            ";path64=\n" +
            "\n" +
            "[ir]\n" +
            ";ir6=0x53\n" +
            ";ir1=0x53\n");
        Assert.Equal("1", ini.Section("aime")!.RawGet("highBaud"));
        Assert.Equal("COM5", ini.Section("led")!.RawGet("serialPort"));
        Assert.Equal("921600", ini.Section("led")!.RawGet("serialBaud"));
        Assert.True(ini.Section("chuniio")!.IsCommented("path32"));
        Assert.Equal("0x53", ini.Section("ir")!.Commented["ir1"]);
        Assert.Equal("0x53", ini.Section("ir")!.Commented["ir6"]);
    }
}

/// <summary>平移自 Dart test/ini_writer_test.dart（apply 5 例）。</summary>
public class IniWriterApplyTests
{
    private static Dictionary<string, IReadOnlyDictionary<string, string>> Config(
        params (string Section, (string Key, string Value)[] Items)[] sections)
    {
        var result = new Dictionary<string, IReadOnlyDictionary<string, string>>();
        foreach (var (section, items) in sections)
        {
            var values = new Dictionary<string, string>();
            foreach (var (key, value) in items) values[key] = value;
            result[section] = values;
        }
        return result;
    }

    [Fact]
    public void UpdatesExistingKeyInPlaceAndPreservesEverythingElse()
    {
        var lines = (
            "; file header comment\n" +
            "[vfs]\n" +
            "amfs=old/path\n" +
            "; Insert the path here (contains ICF1 and ICF2)\n" +
            "option=opt/path\n" +
            "\n" +
            "[unknownSec]\n" +
            "customKey=keepme\n" +
            "\n" +
            "[aime]\n" +
            "enable=1\n").Split('\n').ToList();

        var outText = string.Join('\n', IniWriter.Apply(lines, Config(
            ("vfs", new[] { ("amfs", "new/path"), ("appdata", "app/path") }),
            ("aime", new[] { ("enable", "0") }))));

        Assert.Contains("amfs=new/path", outText);
        Assert.Contains("; file header comment", outText);
        Assert.Contains("[unknownSec]", outText);
        Assert.Contains("customKey=keepme", outText);
        Assert.Contains("; Insert the path here", outText);
        Assert.Contains("enable=0", outText);
        // 缺失键 appdata 追加到 [vfs] 内、[unknownSec] 之前
        var vfsIdx = outText.IndexOf("[vfs]", StringComparison.Ordinal);
        var appdataIdx = outText.IndexOf("appdata=app/path", StringComparison.Ordinal);
        var unknownIdx = outText.IndexOf("[unknownSec]", StringComparison.Ordinal);
        Assert.True(appdataIdx > vfsIdx);
        Assert.True(appdataIdx < unknownIdx);
        // 原有 option 行不丢
        Assert.Contains("option=opt/path", outText);
    }

    [Fact]
    public void CommentedDefaultIsMadeExplicit()
    {
        var lines = (
            "[aime]\n" +
            "enable=1\n" +
            ";highBaud=1\n").Split('\n').ToList();

        var outText = string.Join('\n', IniWriter.Apply(lines, Config(
            ("aime", new[] { ("highBaud", "0") }))));

        Assert.Contains("highBaud=0", outText);
        Assert.DoesNotContain(";highBaud", outText);
    }

    [Fact]
    public void NewSectionAppendedEmptySectionNotCreated()
    {
        var lines = new List<string> { "[vfs]", "amfs=x" };
        var outLines = IniWriter.Apply(lines, Config(
            ("vfs", new[] { ("amfs", "y") }),
            ("led", new[] { ("enable", "1") }),
            ("emptysec", Array.Empty<(string, string)>())));

        var outText = string.Join('\n', outLines);
        Assert.Contains("[led]", outText);
        Assert.Contains("enable=1", outText);
        Assert.DoesNotContain("[emptysec]", outText);
        // led 在 vfs 之后
        Assert.True(outLines.IndexOf("[led]") > outLines.IndexOf("[vfs]"));
    }

    [Fact]
    public void SectionsNotInConfigArePreserved()
    {
        var lines = (
            "[slider]\n" +
            "enable=1\n" +
            "cell1=0x53\n").Split('\n').ToList();

        var outText = string.Join('\n', IniWriter.Apply(lines, Config(
            ("vfs", new[] { ("amfs", "a") }))));

        Assert.Contains("[slider]", outText);
        Assert.Contains("cell1=0x53", outText);
        Assert.Contains("[vfs]", outText);
    }

    [Fact]
    public void SectionNameMatchingIsCaseInsensitiveAndKeepsOriginalHeader()
    {
        var lines = new List<string> { "[VFS]", "amfs=old" };
        var outText = string.Join('\n', IniWriter.Apply(lines, Config(
            ("vfs", new[] { ("amfs", "new"), ("option", "o") }))));

        Assert.Contains("[VFS]", outText);
        Assert.Contains("amfs=new", outText);
        Assert.Contains("option=o", outText);
        Assert.DoesNotContain("[vfs]", outText);
    }
}

internal sealed class TempDir : IDisposable
{
    public TempDir()
    {
        Path = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(),
            "segaio_ini_tests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public void Dispose()
    {
        try { Directory.Delete(Path, recursive: true); }
        catch { /* 清理失败不影响测试结果 */ }
    }
}

/// <summary>平移自 Dart test/ini_writer_test.dart（save 往返 2 例）。</summary>
public class IniWriterSaveTests
{
    [Fact]
    public async Task SaveThenLoadReadsBackNewValuesAndKeepsCommentedDefaults()
    {
        using var tmp = new TempDir();
        var iniPath = System.IO.Path.Combine(tmp.Path, "segatools.ini");
        await File.WriteAllTextAsync(iniPath,
            "[vfs]\n" +
            "amfs=old\n" +
            "option=opt\n" +
            "\n" +
            "[aime]\n" +
            "enable=1\n" +
            ";highBaud=1\n");

        var ok = await IniWriter.SaveAsync(tmp.Path,
            new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["vfs"] = new Dictionary<string, string> { ["amfs"] = "newamfs" },
                ["aime"] = new Dictionary<string, string> { ["enable"] = "0" },
            });
        Assert.True(ok);

        var ini = await IniReader.LoadAsync(tmp.Path);
        Assert.NotNull(ini);
        Assert.Equal("newamfs", ini!.Section("vfs")!.GetString("amfs"));
        Assert.Equal("opt", ini.Section("vfs")!.GetString("option"));
        Assert.False(ini.Section("aime")!.GetBool("enable"));
        // 未被 config 触及的注释默认值仍以注释形式存在
        Assert.True(ini.Section("aime")!.IsCommented("highBaud"));
    }

    [Fact]
    public async Task SaveCreatesFileWhenMissing()
    {
        using var tmp = new TempDir();

        var ok = await IniWriter.SaveAsync(tmp.Path,
            new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["vfs"] = new Dictionary<string, string>
                {
                    ["amfs"] = "a",
                    ["option"] = "b",
                },
            });
        Assert.True(ok);
        var ini = await IniReader.LoadAsync(tmp.Path);
        Assert.NotNull(ini);
        Assert.Equal("a", ini!.Section("vfs")!.GetString("amfs"));
    }
}

/// <summary>平移自 Dart test/ini_cache_test.dart（3 例）。</summary>
public class IniCacheTests
{
    [Fact]
    public async Task LoadHitsCacheReturningSameObject_ThenMtimeChangeReadsNewValue()
    {
        using var tmp = new TempDir();
        var iniPath = System.IO.Path.Combine(tmp.Path, "segatools.ini");
        await File.WriteAllTextAsync(iniPath, "[vfs]\namfs=v1\n[aime]\nenable=1\n");

        var first = await IniReader.LoadAsync(tmp.Path);
        Assert.Equal("v1", first!.Section("vfs")!.GetString("amfs"));

        // mtime 未变时命中缓存，返回同一 IniFile 对象。
        var second = await IniReader.LoadAsync(tmp.Path);
        Assert.Same(first, second);

        // 直接改文件内容（不经 IniWriter），并强制改 mtime 使缓存失效。
        await File.WriteAllTextAsync(iniPath, "[vfs]\namfs=v2\n[aime]\nenable=1\n");
        File.SetLastWriteTimeUtc(iniPath, DateTime.UtcNow.AddHours(1));

        var third = await IniReader.LoadAsync(tmp.Path);
        Assert.Equal("v2", third!.Section("vfs")!.GetString("amfs"));
        Assert.NotSame(first, third);
    }

    [Fact]
    public async Task SaveInvalidatesCache_LoadImmediatelyReadsNewValue()
    {
        using var tmp = new TempDir();
        var iniPath = System.IO.Path.Combine(tmp.Path, "segatools.ini");
        await File.WriteAllTextAsync(iniPath, "[vfs]\namfs=old\n");

        var before = await IniReader.LoadAsync(tmp.Path);
        Assert.Equal("old", before!.Section("vfs")!.GetString("amfs"));

        var ok = await IniWriter.SaveAsync(tmp.Path,
            new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["vfs"] = new Dictionary<string, string> { ["amfs"] = "new" },
            });
        Assert.True(ok);

        var after = await IniReader.LoadAsync(tmp.Path);
        Assert.Equal("new", after!.Section("vfs")!.GetString("amfs"));
        Assert.NotSame(before, after);
    }

    [Fact]
    public async Task InvalidateForcesReread_MissingFileReturnsNull()
    {
        using var tmp = new TempDir();

        Assert.Null(await IniReader.LoadAsync(tmp.Path));

        var iniPath = System.IO.Path.Combine(tmp.Path, "segatools.ini");
        await File.WriteAllTextAsync(iniPath, "[vfs]\namfs=a\n");
        var first = await IniReader.LoadFileAsync(iniPath);
        Assert.Equal("a", first!.Section("vfs")!.GetString("amfs"));

        IniReader.Invalidate(iniPath);
        await File.WriteAllTextAsync(iniPath, "[vfs]\namfs=b\n");
        var second = await IniReader.LoadFileAsync(iniPath);
        Assert.Equal("b", second!.Section("vfs")!.GetString("amfs"));
        Assert.NotSame(first, second);
    }
}
