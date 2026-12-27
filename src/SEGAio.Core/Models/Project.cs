using System.Text.Json;
using System.Text.Json.Serialization;

namespace SEGAio.Models;

/// <summary>
/// </summary>
public sealed class BoolNullableIntJsonConverter : JsonConverter<bool?>
{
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

    [JsonPropertyName("silent_launch")]
    [JsonConverter(typeof(BoolNullableIntJsonConverter))]
    public bool? SilentLaunchOverride { get; set; }

    [JsonPropertyName("auto_revealer")]
    [JsonConverter(typeof(BoolNullableIntJsonConverter))]
    public bool? AutoRevealerOverride { get; set; }

    [JsonPropertyName("is_global_relative")]
    [JsonConverter(typeof(BoolIntJsonConverter))]
    public bool IsGlobalRelative { get; set; }

    public bool EffectiveSilentLaunch(bool global) => SilentLaunchOverride ?? global;

    public bool EffectiveAutoRevealer(bool global) => AutoRevealerOverride ?? global;
}
