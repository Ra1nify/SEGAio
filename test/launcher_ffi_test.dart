import 'dart:io';
import 'package:flutter_test/flutter_test.dart';
import 'package:segaio/shared/bridge/launcher_ffi.dart';

void main() {
  test('launcher FFI: 隐藏窗口执行 bat, 行回调 + 退出回调 + pause 自动通过', () async {
    final tmp = Directory.systemTemp;
    final bat = File('${tmp.path}${Platform.pathSeparator}segaio_ffi_test.bat');
    await bat.writeAsString('@echo off\r\necho hello-ffi\r\npause\r\necho after-pause\r\n');

    final lines = <String>[];
    final exited = <int>[];
    final id = LauncherFfi.instance.start(
      bat.path,
      tmp.path,
      onLine: (l) => lines.add(l),
      onExit: (c) => exited.add(c),
    );
    expect(id, greaterThan(0), reason: 'launcher_start 应返回实例 id');

    final deadline = DateTime.now().add(const Duration(seconds: 8));
    while (exited.isEmpty && DateTime.now().isBefore(deadline)) {
      await Future.delayed(const Duration(milliseconds: 100));
    }

    expect(exited, isNotEmpty, reason: '退出回调应触发; 日志: ${lines.join(' | ')}');
    expect(lines.join('\n'), contains('hello-ffi'));
    expect(lines.join('\n'), contains('after-pause'), reason: 'pause 应被 stdin=null 自动跳过');

    LauncherFfi.instance.disposeAll();
    try {
      await bat.delete();
    } catch (_) {}
  });
}
