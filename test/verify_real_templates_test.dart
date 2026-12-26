import 'dart:io';
import 'package:flutter_test/flutter_test.dart';
import 'package:path/path.dart' as p;
import 'package:segaio/config/registry.dart';
import 'package:segaio/shared/ini_reader.dart';

/// 解析真实 segatools 模板目录（按顺序尝试，找不到返回 null）：
/// 1. 环境变量 SEGAIO_TEMPLATES_DIR
/// 2. build/windows/x64/runner/Debug/data/segatools（本地构建残留）
/// 3. data/segatools（仓库根下手动放置）
/// 4. <仓库根>/build/windows/x64/runner/Debug/data/segatools（以 test 文件位置推导）
String? _templatesRoot() {
  final candidates = <String>[
    if (Platform.environment['SEGAIO_TEMPLATES_DIR'] case final v? when v.isNotEmpty) v,
    p.join(Directory.current.path, 'build', 'windows', 'x64', 'runner', 'Debug', 'data', 'segatools'),
    p.join(Directory.current.path, 'data', 'segatools'),
    p.join(p.dirname(p.dirname(Platform.script.toFilePath())), 'build', 'windows', 'x64', 'runner', 'Debug', 'data', 'segatools'),
  ];
  for (final c in candidates) {
    if (Directory(c).existsSync()) return c;
  }
  return null;
}

/// 端到端验证：真实 segatools 模板中的 section 与 registry 完全对齐，
/// 且每个游戏类型的 sections 均按名称首字母升序排列。
/// 模板目录不可用时跳过（打印原因），不误报失败。
void main() {
  test('真实模板 section 覆盖完整性', () async {
    final root = _templatesRoot();
    if (root == null) {
      // ignore: avoid_print
      print('跳过: 未找到 segatools 模板目录（设置 SEGAIO_TEMPLATES_DIR 或放置于 data/segatools）');
      return;
    }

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
      for (final m in missing) {
        // ignore: avoid_print
        print('缺失 $m');
      }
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
    final root = _templatesRoot();
    if (root == null) {
      // ignore: avoid_print
      print('跳过: 未找到 segatools 模板目录（设置 SEGAIO_TEMPLATES_DIR 或放置于 data/segatools）');
      return;
    }

    final chusan = await IniReader.loadFile(p.join(root, 'chusan', 'segatools.ini'));
    expect(chusan!.section('aime')!.rawGet('highBaud'), '1');          // ;highBaud=1
    expect(chusan.section('led')!.rawGet('serialPort'), 'COM5');      // ;serialPort=COM5
    expect(chusan.section('led')!.rawGet('serialBaud'), '921600');    // ;serialBaud=921600
    expect(chusan.section('chuniio')!.isCommented('path'), isTrue);   // ;path=
    expect(chusan.section('slider')!.commented['cell1'], '0x53');     // ;cell1=0x53

    final mai2 = await IniReader.loadFile(p.join(root, 'mai2', 'segatools.ini'));
    expect(mai2!.section('button')!.commented['p1Btn1'], '0x53');      // ;p1Btn1=0x53
    expect(mai2.section('touch')!.commented['p1TouchA1'], '0x53');    // ;p1TouchA1=0x53
    expect(mai2.section('touch')!.commented['p1DebugInput'], '0');    // ;p1DebugInput=0

    final idz = await IniReader.loadFile(p.join(root, 'idz', 'segatools.ini'));
    expect(idz!.section('netenv')!.commented['addrSuffix'], '12');     // ;addrSuffix=12
  });
}
