import 'dart:io';
import 'package:path/path.dart' as p;

class IniSection {
  final String name;
  final Map<String, String> values;

  /// 以 `;key=value` 注释形式出现的配置项（模板默认值）。
  /// 例如 chusan 模板中的 `;highBaud=1`、`;serialPort=COM5`。
  final Map<String, String> commented;

  const IniSection({
    required this.name,
    required this.values,
    this.commented = const {},
  });

  bool getBool(String key, [bool fallback = false]) {
    final v = values[key];
    if (v == null) return fallback;
    return v == '1';
  }

  int getInt(String key, [int fallback = 0]) {
    final v = values[key];
    if (v == null) return fallback;
    return int.tryParse(v) ?? fallback;
  }

  String getString(String key, [String fallback = '']) {
    return values[key] ?? fallback;
  }

  /// 读取显式值；若不存在则回落到注释形式的值（模板默认）。
  String? rawGet(String key) => values[key] ?? commented[key];

  /// 该 key 当前是否以 `;key=value` 注释形式存在（即模板默认值）。
  bool isCommented(String key) =>
      !values.containsKey(key) && commented.containsKey(key);

  /// 带默认值的 rawGet。
  String rawGetOrDefault(String key, [String fallback = '']) =>
      rawGet(key) ?? fallback;
}

class IniFile {
  final List<IniSection> sections;

  const IniFile({required this.sections});

  IniSection? section(String name) {
    final lower = name.toLowerCase();
    for (final s in sections) {
      if (s.name.toLowerCase() == lower) return s;
    }
    return null;
  }
}

class IniReader {
  static Future<IniFile?> load(String projectPath) async {
    try {
      final file = File(p.join(projectPath, 'segatools.ini'));
      if (!await file.exists()) return null;
      final lines = await file.readAsLines();
      return _parse(lines);
    } catch (_) {
      return null;
    }
  }

  static Future<IniFile?> loadFile(String filePath) async {
    try {
      final file = File(filePath);
      if (!await file.exists()) return null;
      final lines = await file.readAsLines();
      return _parse(lines);
    } catch (_) {
      return null;
    }
  }

  /// 直接从字符串解析（测试与调试用）
  static IniFile parseString(String content) => _parse(content.split('\n'));

  static IniFile _parse(List<String> lines) {    final List<IniSection> sections = [];
    String currentName = '';
    Map<String, String> currentValues = {};
    Map<String, String> currentCommented = {};

    for (var line in lines) {
      final t = line.trim();
      if (t.isEmpty || t.startsWith('#')) continue;
      // 注释行：若匹配 ";key=value"（键名以字母开头）则作为模板默认值记录，否则跳过。
      // 说明性注释（如 "; 1 = Terminal (TM)"）键名是数字，不会误解析。
      if (t.startsWith(';')) {
        final m = RegExp(r'^;\s*([A-Za-z][A-Za-z0-9_]*)\s*=\s*(.*)$').firstMatch(t);
        if (m != null && currentName.isNotEmpty) {
          currentCommented[m.group(1)!.trim()] = m.group(2)!.trim();
        }
        continue;
      }
      if (t.startsWith('[') && t.endsWith(']')) {
        if (currentName.isNotEmpty) {
          sections.add(IniSection(
            name: currentName,
            values: Map.from(currentValues),
            commented: Map.from(currentCommented),
          ));
        }
        currentName = t.substring(1, t.length - 1);
        currentValues = {};
        currentCommented = {};
        continue;
      }
      final parts = t.split('=');
      if (parts.length < 2) continue;
      final k = parts[0].trim();
      final v = parts.sublist(1).join('=').trim();
      currentValues[k] = v;
    }
    if (currentName.isNotEmpty) {
      sections.add(IniSection(
        name: currentName,
        values: Map.from(currentValues),
        commented: Map.from(currentCommented),
      ));
    }
    return IniFile(sections: sections);
  }
}
