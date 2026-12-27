namespace SEGAio.Models;

public enum FieldKind
{
    Text,
    Path,
    Toggle,
    Combo,
    Vk,
    GridVk,
}

/// <summary>
/// </summary>
public sealed record FieldDef(
    string Section,
    string Key,
    string Label,
    FieldKind Kind,
    string DefaultValue = "",
    bool DefaultBool = false,
    IReadOnlyList<string>? Options = null);
