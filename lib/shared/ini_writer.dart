import 'dart:io';
import 'package:path/path.dart' as p;

import 'ini_reader.dart';

/// 无损 INI 写入：保留原文件的注释、未知 section、未知键与原有顺序，
/// 仅把 [config] 中给出的 section.key 更新为新值（原地替换该行）；
/// 尚未出现在文件中的键追加到对应 section 末尾，新 section 追加到文件末尾。
///
/// 此前 pages/modify.dart 直接从 getConfigData() 整文件覆写，会丢失
/// 模板注释、未知键与空 section —— 已由本类取代。
class IniWriter {
  IniWriter._();

  /// 将 [config] 合并写入 {projectPath}/segatools.ini，成功返回 true。
  static Future<bool> save(
    String projectPath,
    Map<String, Map<String, String>> config,
  ) async {
    try {
      final file = File(p.join(projectPath, 'segatools.ini'));
      final lines = await file.exists() ? await file.readAsLines() : <String>[];
      final merged = apply(lines, config);
      await file.writeAsString('${merged.join('\n').trimRight()}\n');
      IniReader.invalidate(file.path);
      return true;
    } catch (e) {
      // ignore: avoid_print
      print('IniWriter save error: $e');
      return false;
    }
  }

  /// 纯函数版本，供单元测试使用：把 [config] 合并进 [lines] 返回新行列表。
  static List<String> apply(
    List<String> lines,
    Map<String, Map<String, String>> config,
  ) {
    // section 名小写 → 待写入的键值（保序，匹配时消费）
    final pending = <String, Map<String, String>>{
      for (final e in config.entries) e.key.toLowerCase(): Map.of(e.value),
    };
    final seenSections = <String>{};
    final out = <String>[];
    String? current; // 当前 section 名（小写）

    void flushPending() {
      final sec = current;
      if (sec == null) return;
      final items = pending[sec];
      if (items == null) return;
      for (final e in items.entries) {
        out.add('${e.key}=${e.value}');
      }
      items.clear();
    }

    final sectionRe = RegExp(r'^\[\s*([^\]]+?)\s*\]\s*$');
    final commentedRe = RegExp(r'^;\s*([A-Za-z][A-Za-z0-9_]*)\s*=');

    for (final line in lines) {
      final t = line.trim();
      final secMatch = sectionRe.firstMatch(t);
      if (secMatch != null) {
        flushPending();
        current = secMatch.group(1)!.toLowerCase();
        seenSections.add(current);
        out.add(line);
        continue;
      }

      final sec = current;
      if (sec != null && pending[sec]?.isNotEmpty == true) {
        String? key;
        if (t.startsWith(';') || t.startsWith('#')) {
          key = commentedRe.firstMatch(t)?.group(1);
        } else if (t.contains('=')) {
          key = t.split('=').first.trim();
        }
        if (key != null && pending[sec]!.containsKey(key)) {
          final value = pending[sec]!.remove(key)!;
          out.add('$key=$value');
          continue;
        }
      }
      out.add(line);
    }
    flushPending();

    // 全新 section 追加到文件末尾（空 section 不创建，与旧行为一致）
    for (final e in config.entries) {
      if (seenSections.contains(e.key.toLowerCase()) || e.value.isEmpty) {
        continue;
      }
      if (out.isNotEmpty && out.last.isNotEmpty) out.add('');
      out.add('[${e.key}]');
      for (final kv in e.value.entries) {
        out.add('${kv.key}=${kv.value}');
      }
    }
    return out;
  }
}
