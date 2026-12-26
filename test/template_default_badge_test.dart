import 'dart:io';
import 'package:fluent_ui/fluent_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:path/path.dart' as p;
import 'package:segaio/config/setting_field.dart';
import 'package:segaio/shared/ini_reader.dart';

void main() {
  group('IniReader.peekIsCommented', () {
    test('缓存命中后可同步查询注释默认值', () async {
      final tmp = await Directory.systemTemp.createTemp('tpl_badge_');
      addTearDown(() => tmp.delete(recursive: true));
      await File(p.join(tmp.path, 'segatools.ini')).writeAsString('''
[aime]
enable=1
;highBaud=1
''');

      // 未加载前缓存未命中返回 null
      expect(IniReader.peekIsCommented(tmp.path, 'aime', 'highBaud'), isNull);

      await IniReader.load(tmp.path);

      expect(IniReader.peekIsCommented(tmp.path, 'aime', 'highBaud'), isTrue);
      expect(IniReader.peekIsCommented(tmp.path, 'aime', 'enable'), isFalse);
      expect(IniReader.peekIsCommented(tmp.path, 'nosec', 'x'), isNull);
    });
  });

  group('SettingField 模板默认徽标', () {
    // testWidgets 处于假异步区，真实文件 IO 必须走 runAsync 或同步 API。
    Future<String> seed(WidgetTester tester) async {
      final tmp = Directory.systemTemp.createTempSync('tpl_badge_w_');
      addTearDown(() {
        if (tmp.existsSync()) tmp.deleteSync(recursive: true);
      });
      File(p.join(tmp.path, 'segatools.ini')).writeAsStringSync('''
[aime]
enable=1
;highBaud=1
''');
      await tester.runAsync(() => IniReader.load(tmp.path));
      return tmp.path;
    }

    Future<void> pumpField(WidgetTester tester, Widget field) async {
      await tester.pumpWidget(
        FluentApp(home: ScaffoldPage(content: field)),
      );
      await tester.pump();
    }

    testWidgets('projectPath 命中注释默认值时显示徽标', (tester) async {
      final dirPath = await seed(tester);
      await pumpField(
        tester,
        SettingField(
          section: 'aime',
          field: 'highBaud',
          label: 'HighBaud',
          projectPath: dirPath,
          child: const TextBox(),
        ),
      );
      expect(find.text('模板默认'), findsOneWidget);
    });

    testWidgets('显式值字段不显示徽标', (tester) async {
      final dirPath = await seed(tester);
      await pumpField(
        tester,
        SettingField(
          section: 'aime',
          field: 'enable',
          label: 'Enable',
          projectPath: dirPath,
          child: const TextBox(),
        ),
      );
      expect(find.text('模板默认'), findsNothing);
    });

    testWidgets('templateDefault 显式覆盖优先', (tester) async {
      await pumpField(
        tester,
        const SettingField(
          section: 'aime',
          field: 'highBaud',
          label: 'HighBaud',
          templateDefault: true,
          child: TextBox(),
        ),
      );
      expect(find.text('模板默认'), findsOneWidget);
    });
  });
}
