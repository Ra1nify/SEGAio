import 'dart:io';

import 'package:flutter_test/flutter_test.dart';
import 'package:path/path.dart' as p;
import 'package:segaio/shared/ini_reader.dart';
import 'package:segaio/shared/ini_writer.dart';

void main() {
  group('IniReader 进程内缓存', () {
    test('load 命中缓存返回同一对象；mtime 变化后读到新值', () async {
      final tmp = await Directory.systemTemp.createTemp('ini_cache_test_');
      addTearDown(() => tmp.delete(recursive: true));
      final iniPath = p.join(tmp.path, 'segatools.ini');
      await File(iniPath).writeAsString('[vfs]\namfs=v1\n[aime]\nenable=1\n');

      final first = await IniReader.load(tmp.path);
      expect(first!.section('vfs')!.getString('amfs'), 'v1');

      // mtime 未变时命中缓存，返回同一 IniFile 对象。
      final second = await IniReader.load(tmp.path);
      expect(identical(first, second), isTrue);

      // 直接改文件内容（不经 IniWriter），并强制改 mtime 使缓存失效。
      await File(iniPath).writeAsString('[vfs]\namfs=v2\n[aime]\nenable=1\n');
      await File(
        iniPath,
      ).setLastModified(DateTime.now().add(const Duration(hours: 1)));

      final third = await IniReader.load(tmp.path);
      expect(third!.section('vfs')!.getString('amfs'), 'v2');
    });

    test('IniWriter.save 后 load 立即读到新值（invalidate 生效）', () async {
      final tmp = await Directory.systemTemp.createTemp('ini_cache_test2_');
      addTearDown(() => tmp.delete(recursive: true));
      final iniPath = p.join(tmp.path, 'segatools.ini');
      await File(iniPath).writeAsString('[vfs]\namfs=old\n');

      final before = await IniReader.load(tmp.path);
      expect(before!.section('vfs')!.getString('amfs'), 'old');

      final ok = await IniWriter.save(tmp.path, {
        'vfs': {'amfs': 'new'},
      });
      expect(ok, isTrue);

      final after = await IniReader.load(tmp.path);
      expect(after!.section('vfs')!.getString('amfs'), 'new');
    });

    test('invalidate 后重新读盘；文件不存在返回 null', () async {
      final tmp = await Directory.systemTemp.createTemp('ini_cache_test3_');
      addTearDown(() => tmp.delete(recursive: true));

      expect(await IniReader.load(tmp.path), isNull);

      final iniPath = p.join(tmp.path, 'segatools.ini');
      await File(iniPath).writeAsString('[vfs]\namfs=a\n');
      final first = await IniReader.loadFile(iniPath);
      expect(first!.section('vfs')!.getString('amfs'), 'a');

      IniReader.invalidate(iniPath);
      await File(iniPath).writeAsString('[vfs]\namfs=b\n');
      final second = await IniReader.loadFile(iniPath);
      expect(second!.section('vfs')!.getString('amfs'), 'b');
      expect(identical(first, second), isFalse);
    });
  });
}
