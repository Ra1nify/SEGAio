namespace SEGAio.Models;

/// <summary>字段控件类型（全量移植阶段补齐 Combo/Vk/Slider 等）。</summary>
public enum FieldKind
{
    Text,
    Path,
    Toggle,
    Combo,
    Vk,
}

/// <summary>
/// 配置字段描述符：与 Flutter 版 registry 的 section/field 定义一一对应，
/// 页面由描述符动态生成控件。
/// </summary>
public sealed record FieldDef(
    string Section,
    string Key,
    string Label,
    FieldKind Kind,
    string DefaultValue = "",
    bool DefaultBool = false,
    IReadOnlyList<string>? Options = null);
