import 'dart:io';
import 'package:archive/archive.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:path/path.dart' as p;
import 'package:segaio/config/registry.dart';
import 'package:segaio/services/segatools_updater.dart';

void main() {
  group('rootEntryNames', () {
    test('按首段去重，目录与同名文件合并为一条', () {
      expect(
        SegatoolsUpdater.rootEntryNames([
          'chusan.zip',
          'chusan/segatools.ini',
          'mai2.zip',
          'README.md',
          'docs/readme.txt',
        ]),
        {'chusan.zip', 'chusan', 'mai2.zip', 'README.md', 'docs'},
      );
    });
  });

  group('missingVarietyZips（不再写死根条目数）', () {
    Set<String> allVarietyZips() => {
      for (final gt in gameTypes) '${gt.id}.zip',
      'doc.zip',
      'README.md',
      'CHANGELOG.md',
    };

    test('registry 全部种类齐备时（含新种类）无缺失', () {
      expect(SegatoolsUpdater.missingVarietyZips(allVarietyZips()), isEmpty);
    });

    test('多出未知种类 zip 不影响校验', () {
      final names = allVarietyZips()..add('somefuture.zip');
      expect(SegatoolsUpdater.missingVarietyZips(names), isEmpty);
    });

    test('缺某个种类时精确报告该种类', () {
      final names = allVarietyZips()..remove('chusan.zip');
      expect(SegatoolsUpdater.missingVarietyZips(names), ['chusan']);
    });

    test('hodzero 已在 registry 中受校验', () {
      expect(gameTypes.any((g) => g.id == 'hodzero'), isTrue);
      final names = allVarietyZips()..remove('hodzero.zip');
      expect(SegatoolsUpdater.missingVarietyZips(names), ['hodzero']);
    });
  });

  group('extractVersionFromReadme', () {
    test('日期版本号（当前上游格式）', () {
      expect(
        SegatoolsUpdater.extractVersionFromReadme(
          '# segatools\nVersion: `2026-12-21`\n',
        ),
        '2026-12-21',
      );
    });

    test('引号包裹与无引号', () {
      expect(
        SegatoolsUpdater.extractVersionFromReadme('Version: "v1.2.3"\n'),
        'v1.2.3',
      );
      expect(
        SegatoolsUpdater.extractVersionFromReadme('Version: 2024.01\n'),
        '2024.01',
      );
    });

    test('无版本行返回 null', () {
      expect(
        SegatoolsUpdater.extractVersionFromReadme('# readme\nnothing\n'),
        isNull,
      );
    });
  });

  group('validateArchive 对真实分发 zip（SEGAIO_TEMPLATES_DIR）', () {
    test('用真实顶层文件拼装外层 archive 应通过校验', () {
      final root = Platform.environment['SEGAIO_TEMPLATES_DIR'];
      if (root == null || !Directory(root).existsSync()) {
        // ignore: avoid_print
        print('跳过: 未设置 SEGAIO_TEMPLATES_DIR');
        return;
      }
      final archive = Archive();
      for (final entity in Directory(root).listSync()) {
        if (entity is File) {
          final bytes = entity.readAsBytesSync();
          archive.addFile(ArchiveFile.bytes(p.basename(entity.path), bytes));
        }
      }
      final version = SegatoolsUpdater.validateArchive(archive);
      expect(version, isNotEmpty);
      // ignore: avoid_print
      print('真实 zip 版本: $version');
    });
  });

  group('extractTagFromUrl', () {
    test('从重定向 URL 提取 tag', () {
      expect(
        SegatoolsUpdater.extractTagFromUrl(
          'https://gitea.tendokyu.moe/TeamTofuShop/segatools/releases/download/2026-12-21/segatools.zip',
        ),
        '2026-12-21',
      );
    });

    test('latest URL 无 tag 返回 null', () {
      expect(
        SegatoolsUpdater.extractTagFromUrl(
          'https://gitea.tendokyu.moe/TeamTofuShop/segatools/releases/download/latest/segatools.zip',
        ),
        isNull,
      );
    });
  });
}
