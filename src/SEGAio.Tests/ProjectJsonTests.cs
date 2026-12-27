using System.Text.Json;
using SEGAio.Models;
using Xunit;

namespace SEGAio.Tests;

/// <summary>Project 与 Flutter 版 projects.json 的双向兼容性（字段名/整数编码/相对路径标志）。</summary>
public sealed class ProjectJsonTests
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    private static Project Sample() => new()
    {
        Id = "1",
        Name = "demo",
        Path = @"F:\games\chusan",
        Type = "chusan",
        CreatedAt = "2026-12-27 10:00",
        SortIndex = 2,
        ErrState = 0,
        IsGlobalRelative = true,
        SilentLaunchOverride = null,
        AutoRevealerOverride = false,
    };

    [Fact]
    public void Serialize_UsesFlutterFieldNamesAndIntEncoding()
    {
        var json = JsonSerializer.Serialize(Sample(), Options);
        Assert.Contains("\"id\": \"1\"", json);
        Assert.Contains("\"name\": \"demo\"", json);
        Assert.Contains("\"path\":", json);
        Assert.Contains("\"variety\": \"chusan\"", json);
        Assert.Contains("\"create_at\": \"2026-12-27 10:00\"", json);
        Assert.Contains("\"is_global_relative\": 1", json);
        Assert.Contains("\"silent_launch\": -1", json);
        Assert.Contains("\"auto_revealer\": 0", json);
        Assert.DoesNotContain("\"Id\"", json);
    }

    [Fact]
    public void Deserialize_ReadsFlutterFormatFile()
    {
        const string json = """
            [{"id":"9","name":"old","path":"D:\\\\g","variety":"mai2","create_at":"2026-01-01 00:00","sort_index":3,"err_state":0,"is_global_relative":1,"silent_launch":-1,"auto_revealer":1}]
            """;
        var list = JsonSerializer.Deserialize<List<Project>>(json, Options);
        var p = Assert.Single(list!);
        Assert.Equal("9", p.Id);
        Assert.Equal("mai2", p.Type);
        Assert.True(p.IsGlobalRelative);
        Assert.Null(p.SilentLaunchOverride);
        Assert.True(p.AutoRevealerOverride);
    }

    [Fact]
    public void Deserialize_ToleratesBoolTokensAndMissingOptionalFields()
    {
        const string json = """
            [{"id":"7","name":"x","path":"D:\\\\g","variety":"mu3","silent_launch":true,"auto_revealer":false}]
            """;
        var list = JsonSerializer.Deserialize<List<Project>>(json, Options);
        var p = Assert.Single(list!);
        Assert.True(p.SilentLaunchOverride);
        Assert.False(p.AutoRevealerOverride);
        Assert.False(p.IsGlobalRelative);
    }

    [Fact]
    public void RoundTrip_PreservesAllFields()
    {
        var original = Sample();
        var json = JsonSerializer.Serialize(original, Options);
        var back = JsonSerializer.Deserialize<Project>(json, Options)!;
        Assert.Equal(original.Id, back.Id);
        Assert.Equal(original.Path, back.Path);
        Assert.Equal(original.IsGlobalRelative, back.IsGlobalRelative);
        Assert.Equal(original.SilentLaunchOverride, back.SilentLaunchOverride);
        Assert.Equal(original.AutoRevealerOverride, back.AutoRevealerOverride);
    }
}
