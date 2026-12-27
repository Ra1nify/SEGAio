using System.Text.Json;
using System.Text.Json.Serialization;

namespace SEGAio.Models;

/// <summary>
/// bool? ↔ 整数的 JSON 转换（与 Flutter 版 silent_launch/auto_revealer 约定一致：
/// 写入 -1=null、1=true、0=false；读取同时兼容布尔 token 与数字，老格式文件可直接读）。
/// </summary>
public sealed class BoolNullableIntJsonConverter : JsonConverter<bool?>
{
    // null 也走 Write：统一写 -1 而不是 JSON null（Flutter 版约定）
    public override bool HandleNull => true;

    public override bool? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType switch
        {
            JsonTokenType.Number => reader.GetInt32() switch { 1 => true, 0 => false, _ => null },
            JsonTokenType.True => true,
            JsonTokenType.False => false,
            _ => null,
        };

    public override void Write(Utf8JsonWriter writer, bool? value, JsonSerializerOptions options) =>
        writer.WriteNumberValue(value switch { true => 1, false => 0, _ => -1 });
}

/// <summary>bool ↔ 整数 1/0（与 Flutter 版 is_global_relative 约定一致，读取兼容布尔 token）。</summary>
public sealed class BoolIntJsonConverter : JsonConverter<bool>
{
    public override bool Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType switch
        {
            JsonTokenType.Number => reader.GetInt32() == 1,
            JsonTokenType.True => true,
            _ => false,
        };

    public override void Write(Utf8JsonWriter writer, bool value, JsonSerializerOptions options) =>
        writer.WriteNumberValue(value ? 1 : 0);
}

/// <summary>
/// 一个已登记的游戏项目。JSON 字段名与 Flutter 版 projects.json 完全一致
/// （variety/create_at/sort_index/err_state/silent_launch/auto_revealer），
/// 新旧版本可互通同一份数据文件。
/// </summary>
public sealed class Project
{
    [JsonPropertyName("id")]
    public required string Id { get; set; }

    [JsonPropertyName("name")]
    public required string Name { get; set; }

    [JsonPropertyName("path")]
    public required string Path { get; set; }

    [JsonPropertyName("variety")]
    public required string Type { get; set; }

    [JsonPropertyName("create_at")]
    public string CreatedAt { get; set; } = "";

    [JsonPropertyName("sort_index")]
    public int SortIndex { get; set; }

    [JsonPropertyName("err_state")]
    public int ErrState { get; set; }

    /// <summary>项目级静默启动覆写；null = 继承全局（JSON -1 或缺失）。</summary>
    [JsonPropertyName("silent_launch")]
    [JsonConverter(typeof(BoolNullableIntJsonConverter))]
    public bool? SilentLaunchOverride { get; set; }

    /// <summary>项目级伴随 Revealer 覆写；null = 继承全局。</summary>
    [JsonPropertyName("auto_revealer")]
    [JsonConverter(typeof(BoolNullableIntJsonConverter))]
    public bool? AutoRevealerOverride { get; set; }

    /// <summary>路径全局相对/绝对（Flutter 版 is_global_relative，1=相对）。</summary>
    [JsonPropertyName("is_global_relative")]
    [JsonConverter(typeof(BoolIntJsonConverter))]
    public bool IsGlobalRelative { get; set; }

    public bool EffectiveSilentLaunch(bool global) => SilentLaunchOverride ?? global;

    public bool EffectiveAutoRevealer(bool global) => AutoRevealerOverride ?? global;
}
