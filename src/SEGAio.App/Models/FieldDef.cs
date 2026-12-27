namespace SEGAio.Models;

/// <summary>字段控件类型（Spike 子集，全量在移植阶段补齐 Combo/Vk/Slider 等）。</summary>
public enum FieldKind
{
    Text,
    Path,
    Toggle,
}

/// <summary>
/// 配置字段描述符：与 Flutter 版 registry 的 section/field 定义一一对应，
/// 页面由描述符动态生成控件（Spike 已验证此路线，移植阶段全量平移）。
/// </summary>
public sealed record FieldDef(
    string Section,
    string Key,
    string Label,
    FieldKind Kind,
    string DefaultValue = "",
    bool DefaultBool = false);
