import 'package:flutter_test/flutter_test.dart';
import 'package:segaio/config/registry.dart';
import 'package:segaio/shared/launch_scripts.dart';

void main() {
  const projectPath = r'C:\Games\test\project';

  group('LaunchScripts.getBatContent 按 registry 生成', () {
    for (final gt in gameTypes) {
      test('${gt.id}: 与 launchCmds / serverProcessNames 一致', () {
        expect(gt.launchCmds, isNotEmpty,
            reason: '${gt.id} 的 launchCmds 为空，生成的 bat 没有启动命令');

        final content = LaunchScripts.getBatContent(gt.id, projectPath);

        expect(content, startsWith('@echo off\r\n'));
        expect(content, contains(r'cd /d "C:\Games\test\project"'));

        // 每条 launchCmd 按顺序出现，background 带 start /min 前缀。
        var lastIndex = -1;
        for (final cmd in gt.launchCmds) {
          expect(content, contains(cmd.exe), reason: '${gt.id} 缺少 ${cmd.exe}');
          final line =
              '${cmd.background ? 'start /min ' : ''}${[cmd.exe, ...cmd.args].join(' ')}';
          final index = content.indexOf(line);
          expect(index, greaterThan(lastIndex),
              reason: '${gt.id} 命令顺序错误或缺失: $line');
          lastIndex = index;
        }

        for (final proc in gt.serverProcessNames) {
          expect(content, contains('taskkill /f /im $proc >nul 2>&1'),
              reason: '${gt.id} 缺少 $proc 的 taskkill 清理行');
        }

        expect(content.trimRight(), endsWith('exit'));
        expect(content, endsWith('exit\r\n'));

        // 全部是 CRLF 换行：去掉 \r\n 后不应残留裸 \n 或裸 \r。
        expect(content, contains('\r\n'));
        final stripped = content.replaceAll('\r\n', '');
        expect(stripped.contains('\n'), isFalse, reason: '存在非 CRLF 的换行');
        expect(stripped.contains('\r'), isFalse, reason: '存在裸 \\r');
      });
    }

    test('未知 variety fallback 含 Unknown variety 与 pause', () {
      final content =
          LaunchScripts.getBatContent('__unknown_variety__', projectPath);
      expect(content, startsWith('@echo off\r\n'));
      expect(content, contains(r'cd /d "C:\Games\test\project"'));
      expect(content, contains('echo Unknown variety: __unknown_variety__'));
      expect(content, contains('pause'));
    });
  });
}
