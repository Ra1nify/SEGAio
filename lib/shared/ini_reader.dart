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

class _CacheEntry {
  final int mtimeMs;
  final IniFile file;

  const _CacheEntry(this.mtimeMs, this.file);
}

class IniReader {
  /// 进程内缓存：normalize 后的绝对路径 → (mtimeMs, IniFile)。
  /// [load]/[loadFile] 命中且 mtime 未变时直接返回同一 [IniFile] 对象；
  /// 文件被外部修改但 mtime 未变时可能读到旧值（[invalidate] 可强制失效，
  /// IniWriter.save 写入后会自动调用）。
  static final Map<String, _CacheEntry> _cache = {};

  static String _cacheKey(String path) {
    var key = p.normalize(p.absolute(path));
    // Windows 文件系统不区分大小写，统一小写避免同文件多份缓存。
    if (Platform.isWindows) key = key.toLowerCase();
    return key;
  }

  /// 移除 [filePath] 的缓存条目，下次 [load]/[loadFile] 将重新读盘。
  static void invalidate(String filePath) {
    _cache.remove(_cacheKey(filePath));
  }

  /// 同步查询缓存：[projectPath] 下 segatools.ini 的 [section] 中，
  /// [key] 是否仅以注释默认值（`;key=value`）形式存在。
  /// 缓存未命中或 section 不存在时返回 null（不触发读盘）。
  static bool? peekIsCommented(String projectPath, String section, String key) {
    final entry = _cache[_cacheKey(p.join(projectPath, 'segatools.ini'))];
    if (entry == null) return null;
    final sec = entry.file.section(section);
    if (sec == null) return null;
    return sec.isCommented(key);
  }

  static Future<IniFile?> load(String projectPath) async {
    return _loadFile(File(p.join(projectPath, 'segatools.ini')));
  }

  static Future<IniFile?> loadFile(String filePath) async {
    return _loadFile(File(filePath));
  }

  static Future<IniFile?> _loadFile(File file) async {
    try {
      final key = _cacheKey(file.path);
      if (!await file.exists()) {
        _cache.remove(key);
        return null;
      }
      final mtimeMs = (await file.stat()).modified.millisecondsSinceEpoch;
      final hit = _cache[key];
      if (hit != null && hit.mtimeMs == mtimeMs) return hit.file;
      final lines = await file.readAsLines();
      final parsed = _parse(lines);
      _cache[key] = _CacheEntry(mtimeMs, parsed);
      return parsed;
    } catch (_) {
      return null;
    }
  }

  /// 直接从字符串解析（测试与调试用）
  static IniFile parseString(String content) => _parse(content.split('\n'));

  static IniFile _parse(List<String> lines) {
    final List<IniSection> sections = [];
    String currentName = '';
    Map<String, String> currentValues = {};
    Map<String, String> currentCommented = {};

    for (var line in lines) {
      final t = line.trim();
      if (t.isEmpty || t.startsWith('#')) continue;
      // 注释行：若匹配 ";key=value"（键名以字母开头）则作为模板默认值记录，否则跳过。
      // 说明性注释（如 "; 1 = Terminal (TM)"）键名是数字，不会误解析。
      if (t.startsWith(';')) {
        final m = RegExp(
          r'^;\s*([A-Za-z][A-Za-z0-9_]*)\s*=\s*(.*)$',
        ).firstMatch(t);
        if (m != null && currentName.isNotEmpty) {
          currentCommented[m.group(1)!.trim()] = m.group(2)!.trim();
        }
        continue;
      }
      if (t.startsWith('[') && t.endsWith(']')) {
        if (currentName.isNotEmpty) {
          sections.add(
            IniSection(
              name: currentName,
              values: Map.from(currentValues),
              commented: Map.from(currentCommented),
            ),
          );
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
      sections.add(
        IniSection(
          name: currentName,
          values: Map.from(currentValues),
          commented: Map.from(currentCommented),
        ),
      );
    }
    return IniFile(sections: sections);
  }
}
