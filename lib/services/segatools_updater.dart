import 'dart:convert';
import 'dart:io';
import 'package:archive/archive.dart';
import 'package:crypto/crypto.dart';
import 'package:path/path.dart' as p;
import '../config/registry.dart';
import '../shared/app_paths.dart';
import 'app_settings.dart';

class SegatoolsUpdater {
  SegatoolsUpdater._();

  static const _downloadUrl =
      'https://gitea.tendokyu.moe/TeamTofuShop/segatools/releases/download/latest/segatools.zip';

  /// 读取已保存的版本号（从 settings.json）
  static Future<String?> getSavedVersion() =>
      AppSettings.savedSegatoolsVersion();

  /// 查询 Gitea 上最新一条 release 里 segatools.zip 资产的 tag 与 sha256
  /// digest（API 资产对象带 digest 字段时才有）。任何失败都返回 null，
  /// 调用方据此降级为结构校验，不依赖此结果成败。
  static Future<({String tag, String? sha256})?> _fetchLatestAsset() async {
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
      String? sha256;
      final assets = first['assets'];
      if (assets is List) {
        for (final a in assets) {
          if (a is Map && a['name'] == 'segatools.zip') {
            final digest = a['digest'];
            if (digest is String && digest.isNotEmpty) {
              sha256 = digest.contains(':')
                  ? digest.split(':').last.trim().toLowerCase()
                  : digest.trim().toLowerCase();
            }
            break;
          }
        }
      }
      return (tag: tag, sha256: sha256);
    } catch (_) {
      return null;
    } finally {
      client.close(force: true);
    }
  }

  /// 静默查询最新 release 的 tag（供状态栏检查用）。
  /// 网络异常 / 非 200 / 响应结构不对时返回 null，不抛异常。
  static Future<String?> fetchLatestTag() async =>
      (await _fetchLatestAsset())?.tag;

  /// 在线更新，[onProgress] 返回 0-100
  static Future<String?> onlineUpdate(
    void Function(int pct)? onProgress,
  ) async {
    final tempDir = await _tempDir();
    final zipPath = p.join(tempDir, 'segatools.zip');

    // 下载前先取最新 release 的 tag/digest（best-effort，取不到不阻塞下载）
    final latestAsset = await _fetchLatestAsset();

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

    // 校验（stdout 中的 url_effective 供 _processZip 成功时提取 tag；
    // digest 仅在线路径有，本地更新没有可核对的期望值）
    return _processZip(
      zipPath,
      tempDir,
      urlEffective: stdoutText,
      expectedSha256: latestAsset?.sha256,
      fallbackTag: latestAsset?.tag,
    );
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

  /// 外层 zip 的顶层条目名集合（目录与文件同名视为一条）。
  static Set<String> rootEntryNames(Iterable<String> entryNames) =>
      entryNames.map((n) => n.split('/').first).toSet();

  /// registry 中受支持种类在外层 zip 里缺失的种类 id 列表。
  /// 不再写死根条目总数：新增种类（多出 zip）不影响校验，种类下架时
  /// 从 registry 删除即自动收紧要求。
  static List<String> missingVarietyZips(Set<String> topLevel) => [
    for (final gt in gameTypes)
      if (!topLevel.contains('${gt.id}.zip')) gt.id,
  ];

  /// 从 README 内容提取版本号（`Version: `2026-12-21`` 等格式）。
  static String? extractVersionFromReadme(String content) {
    final re = RegExp(
      r"Version:\s*['`\x22]?(.+?)['`\x22]?\s*$",
      multiLine: true,
    );
    final match = re.firstMatch(content);
    final v = match?.group(1)?.trim();
    return (v == null || v.isEmpty) ? null : v;
  }

  /// 从 curl 的 url_effective 中提取 release tag（`.../download/<tag>/...`）。
  /// 未发生重定向时这里是字面量 `latest`，不能当版本号用，返回 null。
  static String? extractTagFromUrl(String url) {
    final tag = RegExp(
      r'/releases/download/([^/]+)/',
    ).firstMatch(url)?.group(1);
    return (tag == null || tag.isEmpty || tag == 'latest') ? null : tag;
  }

  /// 指定种类的内层 zip 是否可解且含 segatools.ini（模板链路冒烟检查）。
  static bool _innerHasTemplateIni(Archive archive, String variety) {
    try {
      for (final e in archive) {
        if (e.name == '$variety.zip' && e.isFile) {
          final inner = ZipDecoder().decodeBytes(e.content as List<int>);
          return inner.any(
            (ie) =>
                ie.name == 'segatools.ini' ||
                ie.name.endsWith('/segatools.ini'),
          );
        }
      }
    } catch (_) {}
    return false;
  }

  /// 对已解码的外层 archive 做结构校验（②–⑤ 步）并返回版本号；不带
  /// sha256 核对（那步在 read bytes 后、解码前由 [_processZip] 完成）。
  /// 公开以便测试用真实分发目录拼装的外层 zip 做端到端校验。
  static String validateArchive(
    Archive archive, {
    String? urlEffective,
    String? fallbackTag,
  }) {
    // ② README 必须存在且可解码
    ArchiveFile? readme;
    for (final f in archive) {
      if (f.name == 'README.md' || f.name.endsWith('/README.md')) {
        readme = f;
        break;
      }
    }
    if (readme == null) {
      throw Exception('Invalid zip: README.md missing');
    }

    // ③ 受支持种类的内层 zip 必须齐全
    final missing = missingVarietyZips(
      rootEntryNames(archive.map((f) => f.name)),
    );
    if (missing.isNotEmpty) {
      throw Exception(
        'Invalid zip: missing variety archives: ${missing.join(', ')}',
      );
    }

    // ④ 样本内层模板必须可提取
    if (!_innerHasTemplateIni(archive, 'chusan')) {
      throw Exception('Invalid zip: chusan.zip missing segatools.ini template');
    }

    // ⑤ 版本号：README → 重定向 tag → API tag
    final version =
        extractVersionFromReadme(utf8.decode(readme.content as List<int>)) ??
        extractTagFromUrl(urlEffective ?? '') ??
        fallbackTag;
    if (version == null || version.isEmpty) {
      throw Exception('Could not determine segatools version (README/tag)');
    }
    return version;
  }

  /// 校验 zip 并持久化，返回版本号。
  ///
  /// 校验链（不写死条目总数）：① 在线时 sha256 与 Gitea API 资产 digest
  /// 核对；② 外层可解码且根目录有 README.md；③ registry 受支持种类的
  /// `{id}.zip` 齐全；④ 样本种类内层可解并含 segatools.ini 模板。
  /// 版本号来源：README 优先，其次下载重定向 tag、API tag 兜底。
  /// [urlEffective]/[fallbackTag] 仅在线更新传入；本地更新只有结构校验。
  static Future<String?> _processZip(
    String zipPath,
    String tempDir, {
    String? urlEffective,
    String? expectedSha256,
    String? fallbackTag,
  }) async {
    try {
      // 读 zip
      final bytes = await File(zipPath).readAsBytes();

      // ① digest 核对（仅当 API 给出期望值时）
      if (expectedSha256 != null && expectedSha256.isNotEmpty) {
        final actual = sha256.convert(bytes).toString().toLowerCase();
        if (actual != expectedSha256.toLowerCase()) {
          throw Exception(
            'sha256 mismatch (expected $expectedSha256, got $actual)',
          );
        }
      }

      final archive = ZipDecoder().decodeBytes(bytes);
      final version = validateArchive(
        archive,
        urlEffective: urlEffective,
        fallbackTag: fallbackTag,
      );

      // 通过校验 — 归档到 data/
      final dataDir = await AppPaths.ensureDataDir();
      await File(zipPath).copy(p.join(dataDir, 'segatools.zip'));
      await _updateVersionInSettings(version);

      // 记录 release tag（优先重定向 URL，其次 API 查询结果）
      final tag = extractTagFromUrl(urlEffective ?? '') ?? fallbackTag;
      if (tag != null && tag.isNotEmpty) {
        try {
          final settings = await AppSettings.load();
          settings.segatoolsTag = tag;
          await settings.save();
        } catch (_) {}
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
