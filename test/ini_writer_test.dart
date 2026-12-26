import 'dart:io';
import 'package:flutter_test/flutter_test.dart';
import 'package:path/path.dart' as p;
import 'package:segaio/shared/ini_writer.dart';
import 'package:segaio/shared/ini_reader.dart';

void main() {
  group('IniWriter.apply 无损合并', () {
    test('原地更新已有键，保留注释/未知 section/未知键与顺序', () {
      final lines = '''
; file header comment
[vfs]
amfs=old/path
; Insert the path here (contains ICF1 and ICF2)
option=opt/path

[unknownSec]
customKey=keepme

[aime]
enable=1
'''.split('\n');

      final out = IniWriter.apply(lines, {
        'vfs': {'amfs': 'new/path', 'appdata': 'app/path'},
        'aime': {'enable': '0'},
      }).join('\n');

      expect(out, contains('amfs=new/path'));
      expect(out, contains('; file header comment'));
      expect(out, contains('[unknownSec]'));
      expect(out, contains('customKey=keepme'));
      expect(out, contains('; Insert the path here'));
      expect(out, contains('enable=0'));
      // 缺失键 appdata 追加到 [vfs] 内、[unknownSec] 之前
      final vfsIdx = out.indexOf('[vfs]');
      final appdataIdx = out.indexOf('appdata=app/path');
      final unknownIdx = out.indexOf('[unknownSec]');
      expect(appdataIdx, greaterThan(vfsIdx));
      expect(appdataIdx, lessThan(unknownIdx));
      // 原有 option 行不丢
      expect(out, contains('option=opt/path'));
    });

    test('注释默认值 ;key=value 被显式化为 key=value', () {
      final lines = '''
[aime]
enable=1
;highBaud=1
'''.split('\n');

      final out = IniWriter.apply(lines, {
        'aime': {'highBaud': '0'},
      }).join('\n');

      expect(out, contains('highBaud=0'));
      expect(out, isNot(contains(';highBaud')));
    });

    test('全新 section 追加到文件末尾；空 section 不创建', () {
      final lines = ['[vfs]', 'amfs=x'];
      final out = IniWriter.apply(lines, {
        'vfs': {'amfs': 'y'},
        'led': {'enable': '1'},
        'emptysec': <String, String>{},
      });

      expect(out.join('\n'), contains('[led]'));
      expect(out.join('\n'), contains('enable=1'));
      expect(out.join('\n'), isNot(contains('[emptysec]')));
      // led 在 vfs 之后
      expect(out.indexOf('[led]'), greaterThan(out.indexOf('[vfs]')));
    });

    test('config 中没有的 section 原样保留（不被删除）', () {
      final lines = '''
[slider]
enable=1
cell1=0x53
'''.split('\n');

      final out = IniWriter.apply(lines, {
        'vfs': {'amfs': 'a'},
      }).join('\n');

      expect(out, contains('[slider]'));
      expect(out, contains('cell1=0x53'));
      expect(out, contains('[vfs]'));
    });

    test('section 名大小写不敏感匹配，保留原标题行', () {
      final lines = ['[VFS]', 'amfs=old'];
      final out = IniWriter.apply(lines, {
        'vfs': {'amfs': 'new', 'option': 'o'},
      }).join('\n');

      expect(out, contains('[VFS]'));
      expect(out, contains('amfs=new'));
      expect(out, contains('option=o'));
      expect(out, isNot(contains('[vfs]')));
    });
  });

  group('IniWriter.save 文件往返', () {
    test('写入后 IniReader 能读回新值且注释默认值保留', () async {
      final tmp = await Directory.systemTemp.createTemp('ini_writer_test_');
      addTearDown(() => tmp.delete(recursive: true));
      final iniPath = p.join(tmp.path, 'segatools.ini');
      await File(iniPath).writeAsString('''
[vfs]
amfs=old
option=opt

[aime]
enable=1
;highBaud=1
''');

      final ok = await IniWriter.save(tmp.path, {
        'vfs': {'amfs': 'newamfs'},
        'aime': {'enable': '0'},
      });
      expect(ok, isTrue);

      final ini = await IniReader.load(tmp.path);
      expect(ini!.section('vfs')!.getString('amfs'), 'newamfs');
      expect(ini.section('vfs')!.getString('option'), 'opt');
      expect(ini.section('aime')!.getBool('enable'), isFalse);
      // 未被 config 触及的注释默认值仍以注释形式存在
      expect(ini.section('aime')!.isCommented('highBaud'), isTrue);
    });

    test('文件不存在时新建', () async {
      final tmp = await Directory.systemTemp.createTemp('ini_writer_test2_');
      addTearDown(() => tmp.delete(recursive: true));

      final ok = await IniWriter.save(tmp.path, {
        'vfs': {'amfs': 'a', 'option': 'b'},
      });
      expect(ok, isTrue);
      final ini = await IniReader.load(tmp.path);
      expect(ini!.section('vfs')!.getString('amfs'), 'a');
    });
  });
}
