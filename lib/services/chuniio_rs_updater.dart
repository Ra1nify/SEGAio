import 'dart:convert';
import 'dart:io';

import 'package:archive/archive.dart';
import 'package:path/path.dart' as p;

import '../shared/app_paths.dart';

class ChuniioRsAsset {
  final String tag;
  final String assetName;
  final String url;

  const ChuniioRsAsset({
    required this.tag,
    required this.assetName,
    required this.url,
  });
}

class ChuniioRsUpdater {
  ChuniioRsUpdater._();

  static const _releasesApi =
      'https://gitea.tendokyu.moe/api/v1/repos/beerpsi/chuniio-rs/releases?limit=10';

  /// 纯函数：从单个 release 中选出目标 windows 资产。
  ///
  /// 必须排除含 `-linux-` 的资产；资产名形如
  /// `chuniio-rs-chusan-v0.1.6.zip` / `chuniio-rs-chuni-v0.1.6.zip`。
  static ChuniioRsAsset? pickAsset(
    Map<String, dynamic> release, {
    required bool isChusan,
  }) {
    final prefix = isChusan ? 'chuniio-rs-chusan-' : 'chuniio-rs-chuni-';
    final tag = release['tag_name'] as String? ?? '';
    final assets = release['assets'];
    if (assets is! List) return null;
    for (final a in assets) {
      if (a is! Map) continue;
      final name = a['name'] as String?;
      final url = a['browser_download_url'] as String?;
      if (name == null || url == null) continue;
      if (!name.startsWith(prefix)) continue;
      if (!name.endsWith('.zip')) continue;
      if (name.contains('-linux-')) continue;
      return ChuniioRsAsset(tag: tag, assetName: name, url: url);
    }
    return null;
  }

  /// GET releases API（倒序），返回第一个含目标资产的 release。
  static Future<ChuniioRsAsset?> fetchLatest({required bool isChusan}) async {
    final client = HttpClient();
    try {
      final request = await client.getUrl(Uri.parse(_releasesApi));
      request.headers.set(HttpHeaders.acceptHeader, 'application/json');
      final response = await request.close();
      final body = await response.transform(utf8.decoder).join();
      if (response.statusCode != 200) {
        throw Exception(
          'chuniio-rs releases API failed: HTTP ${response.statusCode}',
        );
      }
      final decoded = jsonDecode(body);
      if (decoded is! List) {
        throw Exception('chuniio-rs releases API: unexpected response');
      }
      for (final r in decoded) {
        if (r is! Map<String, dynamic>) continue;
        final asset = pickAsset(r, isChusan: isChusan);
        if (asset != null) return asset;
      }
      return null;
    } finally {
      client.close(force: true);
    }
  }

  /// 用 curl 下载资产 zip 并解压到
  /// `{dataDir}/chuniio-rs/{tag}/{chusan|chuni}/`（已存在文件覆盖），
  /// tag 写入 `{dataDir}/chuniio-rs/version.txt`，返回解压目录。
  static Future<String> downloadAndExtract(
    ChuniioRsAsset asset, {
    required bool isChusan,
    void Function(int)? onProgress,
  }) async {
    final flavor = isChusan ? 'chusan' : 'chuni';
    final tempDir = p.join(
      Platform.environment['TEMP'] ??
          Platform.environment['TMP'] ??
          Directory.systemTemp.path,
      'segaio_chuniio_rs_${DateTime.now().millisecondsSinceEpoch}',
    );
    await Directory(tempDir).create(recursive: true);
    final zipPath = p.join(tempDir, asset.assetName);

    try {
      onProgress?.call(0);
      final proc = await Process.start('curl', [
        '-L',
        '--progress-bar',
        '-o',
        zipPath,
        asset.url,
      ], workingDirectory: tempDir);

      proc.stderr.transform(utf8.decoder).listen((data) {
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
      if (exit != 0) throw Exception('curl exit code: $exit');
      onProgress?.call(100);

      final bytes = await File(zipPath).readAsBytes();
      final archive = ZipDecoder().decodeBytes(bytes);

      final root = p.join(AppPaths.dataDir, 'chuniio-rs');
      final destDir = p.join(root, asset.tag, flavor);
      await Directory(destDir).create(recursive: true);

      for (final entry in archive) {
        if (!entry.isFile) continue;
        final outFile = File(p.join(destDir, entry.name));
        await outFile.parent.create(recursive: true);
        await outFile.writeAsBytes(entry.content as List<int>);
      }

      await Directory(root).create(recursive: true);
      await File(p.join(root, 'version.txt')).writeAsString(asset.tag);
      return destDir;
    } finally {
      try {
        await Directory(tempDir).delete(recursive: true);
      } catch (_) {}
    }
  }

  /// 检查 chusan 口味是否有更新：当前版本 vs 最新 release tag。
  /// 抓取失败时吞掉异常，返回 (current, null, false)。
  static Future<({String? current, String? latest, bool hasUpdate})>
  checkUpdate() async {
    String? current;
    try {
      current = await savedVersion();
    } catch (_) {
      return (current: null, latest: null, hasUpdate: false);
    }
    try {
      final asset = await fetchLatest(isChusan: true);
      final latest = asset?.tag;
      final hasUpdate = current != null && latest != null && current != latest;
      return (current: current, latest: latest, hasUpdate: hasUpdate);
    } catch (_) {
      return (current: current, latest: null, hasUpdate: false);
    }
  }

  /// 读取已下载版本（version.txt），不存在返回 null。
  static Future<String?> savedVersion() async {
    final file = File(p.join(AppPaths.dataDir, 'chuniio-rs', 'version.txt'));
    if (!await file.exists()) return null;
    final v = (await file.readAsString()).trim();
    return v.isEmpty ? null : v;
  }

  /// 列出 [flavorDir] 下的 .dll 文件（按名排序）；目录不存在返回空。
  static List<File> listDlls(String flavorDir) {
    final dir = Directory(flavorDir);
    if (!dir.existsSync()) return [];
    final files =
        dir
            .listSync()
            .whereType<File>()
            .where((f) => f.path.toLowerCase().endsWith('.dll'))
            .toList()
          ..sort((a, b) => p.basename(a.path).compareTo(p.basename(b.path)));
    return files;
  }
}
