import 'dart:convert';
import 'dart:io';
import 'package:archive/archive.dart';
import 'package:path/path.dart' as p;
import '../shared/app_paths.dart';
import 'app_settings.dart';

class SegatoolsUpdater {
  SegatoolsUpdater._();

  static const _downloadUrl =
      'https://gitea.tendokyu.moe/TeamTofuShop/segatools/releases/download/latest/segatools.zip';

  /// 读取已保存的版本号（从 settings.json）
  static Future<String?> getSavedVersion() =>
      AppSettings.savedSegatoolsVersion();

  /// 静默查询最新 release 的 tag（供状态栏检查用）。
  /// 网络异常 / 非 200 / 响应结构不对时返回 null，不抛异常。
  static Future<String?> fetchLatestTag() async {
    final client = HttpClient();
    try {
      final request = await client.getUrl(
        Uri.parse(
          'https://gitea.tendokyu.moe/api/v1/repos/TeamTofuShop/segatools/releases?limit=1',
        ),
      );
      request.headers.set(HttpHeaders.acceptHeader, 'application/json');
      final response = await request.close();
      final body = await response.transform(utf8.decoder).join();
      if (response.statusCode != 200) return null;
      final decoded = jsonDecode(body);
      if (decoded is! List || decoded.isEmpty) return null;
      final first = decoded.first;
      if (first is! Map) return null;
      final tag = first['tag_name'];
      if (tag is! String || tag.isEmpty) return null;
      return tag;
    } catch (_) {
      return null;
    } finally {
      client.close(force: true);
    }
  }

  /// 在线更新，[onProgress] 返回 0-100
  static Future<String?> onlineUpdate(
    void Function(int pct)? onProgress,
  ) async {
    final tempDir = await _tempDir();
    final zipPath = p.join(tempDir, 'segatools.zip');

    // curl --progress-bar 原生输出百分比
    // -w %{url_effective} 在重定向后输出最终下载 URL（latest 将被替换为 tag）
    onProgress?.call(0);
    String stdoutText = '';
    try {
      final proc = await Process.start('curl', [
        '-L',
        '--progress-bar',
        '-o',
        zipPath,
        '-w',
        '%{url_effective}',
        _downloadUrl,
      ], workingDirectory: tempDir);

      final stdoutFuture = proc.stdout.transform(utf8.decoder).join();

      proc.stderr.transform(utf8.decoder).listen((data) {
        // --progress-bar 输出格式: "############################# 45.0%\r"
        // 用 \r 分割每行，提取数字+% 部分
        for (final line in data.split('\r')) {
          final m = RegExp(r'(\d+(?:\.\d+)?)\s*%').firstMatch(line);
          if (m != null) {
            final pct = double.tryParse(
              m.group(1) ?? '',
            )?.round().clamp(0, 100);
            if (pct != null) onProgress?.call(pct);
          }
        }
      });

      final exit = await proc.exitCode;
      stdoutText = await stdoutFuture;
      if (exit != 0) throw Exception('curl exit code: $exit');
    } catch (e) {
      throw Exception('Download failed: $e');
    }

    // 校验（stdout 中的 url_effective 供 _processZip 成功时提取 tag）
    return _processZip(zipPath, tempDir, urlEffective: stdoutText);
  }

  /// 本地更新 — 传入 zip 文件路径
  static Future<String?> localUpdate(String zipPath) async {
    final tempDir = await _tempDir();
    final dest = p.join(tempDir, 'segatools.zip');
    await File(zipPath).copy(dest);
    return _processZip(dest, tempDir);
  }

  /// 重置 — 清除 settings.json 中的版本记录
  static Future<void> reset() async {
    await _updateVersionInSettings(null);
  }

  /// 从 segatools.zip 中读取 varieties 对应的 segatools.ini 模板内容
  static Future<String?> getTemplateIni(String variety) async {
    try {
      final zipPath = p.join(AppPaths.dataDir, 'segatools.zip');
      final zipFile = File(zipPath);
      if (!await zipFile.exists()) return null;
      final outerBytes = await zipFile.readAsBytes();
      final outerArchive = ZipDecoder().decodeBytes(outerBytes);
      // 外层找到 {variety}.zip
      final innerEntry = outerArchive.firstWhere(
        (e) => e.name == '$variety.zip' && e.isFile,
      );
      final innerBytes = innerEntry.content as List<int>;
      final innerArchive = ZipDecoder().decodeBytes(innerBytes);
      // 内层找 segatools.ini
      for (final entry in innerArchive) {
        if (entry.name == 'segatools.ini' ||
            entry.name.endsWith('/segatools.ini')) {
          return utf8.decode(entry.content as List<int>);
        }
      }
    } catch (_) {}
    return null;
  }

  // ── 内部 ──

  /// 校验 zip 并持久化，返回版本号或 null。
  /// [urlEffective] 非空（在线更新）时，成功后从
  /// `.../releases/download/<tag>/...` 中提取 tag 写入 segatoolsTag；
  /// 抽不到则不写。本地更新不传该参数，不动 segatoolsTag。
  static Future<String?> _processZip(
    String zipPath,
    String tempDir, {
    String? urlEffective,
  }) async {
    try {
      // 读 zip
      final bytes = await File(zipPath).readAsBytes();
      final archive = ZipDecoder().decodeBytes(bytes);

      // ① 检查根目录条目数（21）
      final rootEntries = <String>{};
      for (final f in archive) {
        final top = f.name.split('/').first;
        rootEntries.add(top);
      }
      if (rootEntries.length != 21) {
        throw Exception(
          'Invalid zip: ${rootEntries.length} root entries (expected 21)',
        );
      }

      // ② 读取 README.md 获取版本号
      String? version;
      for (final f in archive) {
        if (f.name == 'README.md' || f.name.endsWith('/README.md')) {
          final content = utf8.decode(f.content as List<int>);
          final re = RegExp(
            r"Version:\s*['`\x22]?(.+?)['`\x22]?\s*$",
            multiLine: true,
          );
          final match = re.firstMatch(content);
          if (match != null) version = match.group(1)?.trim();
          break;
        }
      }
      if (version == null || version.isEmpty) {
        throw Exception('Could not extract version from README.md');
      }

      // 通过校验 — 归档到 data/
      final dataDir = await AppPaths.ensureDataDir();
      await File(zipPath).copy(p.join(dataDir, 'segatools.zip'));
      await _updateVersionInSettings(version);

      // 从 curl 的 url_effective 中提取 release tag（如 v1.2.3）
      if (urlEffective != null) {
        final m = RegExp(
          r'/releases/download/([^/]+)/',
        ).firstMatch(urlEffective);
        final tag = m?.group(1);
        if (tag != null && tag.isNotEmpty) {
          try {
            final settings = await AppSettings.load();
            settings.segatoolsTag = tag;
            await settings.save();
          } catch (_) {}
        }
      }

      return version;
    } catch (e) {
      // 清理 temp
      try {
        await Directory(tempDir).delete(recursive: true);
      } catch (_) {}
      rethrow;
    }
  }

  /// 写入/清除 settings.json 中的 segatoolsVersion
  static Future<void> _updateVersionInSettings(String? version) =>
      AppSettings.setSegatoolsVersion(version);

  static Future<String> _tempDir() async {
    final dir = Directory(
      p.join(
        Platform.environment['TEMP'] ?? Platform.environment['TMP'] ?? '.',
        'segaio_update_${DateTime.now().millisecondsSinceEpoch}',
      ),
    );
    await dir.create(recursive: true);
    return dir.path;
  }
}
