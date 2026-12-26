import 'dart:io';

import 'package:flutter_test/flutter_test.dart';
import 'package:segaio/revealer/minor_match.dart';
import 'package:segaio/shared/project.dart';

void main() {
  group('MinorMatcher.matchForProject', () {
    Future<Project> projectWithIni(String variety, String ini) async {
      final dir = await Directory.systemTemp.createTemp('segatools_match_');
      addTearDown(() async {
        if (await dir.exists()) await dir.delete(recursive: true);
      });
      await File('${dir.path}${Platform.pathSeparator}segatools.ini')
          .writeAsString(ini);
      return Project(
        id: 'test-id',
        name: 'Test Project',
        path: dir.path,
        type: variety,
        createdAt: '2026-01-01',
        sortIndex: 0,
        errState: 0,
      );
    }

    test('chusan path64 tasoller_v2 -> (chusan, Chusan, TasollerV2)', () async {
      final project = await projectWithIni(
        'chusan',
        '[chuniio]\npath64=D:\\dlls\\chuniio_tasoller_v2_x64.dll\n',
      );

      final match = await MinorMatcher.matchForProject(project);

      expect(match, isNotNull);
      expect(match!.variety, 'chusan');
      expect(match.family, 'Chusan');
      expect(match.minor, 'TasollerV2');
    });

    test('chuni path laverita_v2 -> (chuni, Chusan, LaveritaV2)', () async {
      final project = await projectWithIni(
        'chuni',
        '[chuniio]\npath=D:\\dlls\\laverita_v2.dll\n',
      );

      final match = await MinorMatcher.matchForProject(project);

      expect(match, isNotNull);
      expect(match!.variety, 'chuni');
      expect(match.family, 'Chusan');
      expect(match.minor, 'LaveritaV2');
    });

    test('mu3 path Yuangeki -> (mu3, Mu3, Yuangeki)', () async {
      final project = await projectWithIni(
        'mu3',
        '[mu3io]\npath=D:\\dlls\\mu3io_Yuangeki.dll\n',
      );

      final match = await MinorMatcher.matchForProject(project);

      expect(match, isNotNull);
      expect(match!.variety, 'mu3');
      expect(match.family, 'Mu3');
      expect(match.minor, 'Yuangeki');
    });

    test('empty path -> null', () async {
      final project = await projectWithIni(
        'chusan',
        '[chuniio]\npath64=\npath32=\npath=\n',
      );

      expect(await MinorMatcher.matchForProject(project), isNull);
    });

    test('unknown dll name -> null', () async {
      final project = await projectWithIni(
        'chusan',
        '[chuniio]\npath=D:\\dlls\\some_random.dll\n',
      );

      expect(await MinorMatcher.matchForProject(project), isNull);
    });

    test('path64 candidate wins over path32', () async {
      final project = await projectWithIni(
        'chusan',
        '[chuniio]\n'
        'path32=D:\\dlls\\chuniio_tasoller.dll\n'
        'path64=D:\\dlls\\chuniio_laverita_v3_x64.dll\n',
      );

      final match = await MinorMatcher.matchForProject(project);

      expect(match, isNotNull);
      expect(match!.minor, 'LaveritaV3');
    });
  });
}
