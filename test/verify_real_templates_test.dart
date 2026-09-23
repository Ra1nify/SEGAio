import 'dart:io';
import 'package:flutter_test/flutter_test.dart';
import 'package:path/path.dart' as p;
import 'package:segaio/config/registry.dart';
import 'package:segaio/shared/ini_reader.dart';

/// 端到端验证：真实 segatools 模板中的 section 与 registry 完全对齐，
/// 且每个游戏类型的 sections 均按名称首字母升序排列。
void main() {
  test('真实模板 section 覆盖完整性', () async {
    final root = r'F:\CODEX\SEGAIO\build\windows\x64\runner\Debug\data\segatools';

    final missing = <String>[];
    var total = 0;
    for (final dir in Directory(root).listSync().whereType<Directory>()) {
      for (final iniFile in dir.listSync().whereType<File>().where((f) => f.path.endsWith('.ini'))) {
        final gt = findGameTypeById(p.basename(dir.path));
        if (gt == null) continue;
        final ini = await IniReader.loadFile(iniFile.path);
        if (ini == null) continue;
        final covered = gt.sections.map((s) => s.name).toSet();
        for (final section in ini.sections) {
          total++;
          if (!covered.contains(section.name)) {
            missing.add('[${section.name}] in ${p.basename(dir.path)}/${p.basename(iniFile.path)}');
          }
        }
      }
    }
    // ignore: avoid_print
    print('\n统计: 真实模板共 $total 个 section');
    if (missing.isNotEmpty) {
      for (final m in missing) { print('缺失 $m'); }
    }
    expect(missing, isEmpty, reason: '以下 section 未被 registry 覆盖: $missing');
  });

  test('每个游戏类型的 sections 按名称首字母升序', () {
    for (final gt in gameTypes) {
      final names = gt.sections.map((s) => s.name).toList();
      final sorted = [...names]..sort();
      expect(names, sorted, reason: '${gt.id} 的 sections 未按首字母排序: $names');
    }
  });

  test('sortedGameTypes 按 label 首字母升序', () {
    final labels = sortedGameTypes.map((g) => g.label).toList();
    final sorted = [...labels]..sort((a, b) => a.toLowerCase().compareTo(b.toLowerCase()));
    expect(labels, sorted, reason: 'sortedGameTypes 未按首字母排序: $labels');
  });

  test('真实模板注释项能被解析为 commented', () async {
    final chusan = await IniReader.loadFile(
        r'F:\CODEX\SEGAIO\build\windows\x64\runner\Debug\data\segatools\chusan\segatools.ini');
    expect(chusan!.section('aime')!.rawGet('highBaud'), '1');          // ;highBaud=1
    expect(chusan.section('led')!.rawGet('serialPort'), 'COM5');      // ;serialPort=COM5
    expect(chusan.section('led')!.rawGet('serialBaud'), '921600');    // ;serialBaud=921600
    expect(chusan.section('chuniio')!.isCommented('path'), isTrue);   // ;path=
    expect(chusan.section('slider')!.commented['cell1'], '0x53');     // ;cell1=0x53

    final mai2 = await IniReader.loadFile(
        r'F:\CODEX\SEGAIO\build\windows\x64\runner\Debug\data\segatools\mai2\segatools.ini');
    expect(mai2!.section('button')!.commented['p1Btn1'], '0x53');      // ;p1Btn1=0x53
    expect(mai2.section('touch')!.commented['p1TouchA1'], '0x53');    // ;p1TouchA1=0x53
    expect(mai2.section('touch')!.commented['p1DebugInput'], '0');    // ;p1DebugInput=0

    final idz = await IniReader.loadFile(
        r'F:\CODEX\SEGAIO\build\windows\x64\runner\Debug\data\segatools\idz\segatools.ini');
    expect(idz!.section('netenv')!.commented['addrSuffix'], '12');     // ;addrSuffix=12
  });
}
