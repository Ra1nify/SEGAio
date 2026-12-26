import '../config/registry.dart';

/// 基于 registry 生成 launch.bat 内容。
///
/// registry（lib/config/registry.dart）是启动命令的唯一数据源：
/// 每个 [GameType] 的 `launchCmds` / `serverProcessNames` 决定生成内容，
/// 本文件不再硬编码任何 variety 的启动命令，避免两份数据源漂移。
class LaunchScripts {
  /// 返回对应 variety 的 launch.bat 内容（CRLF 换行，bat 文件要求）。
  static String getBatContent(String variety, String projectPath) {
    final buf = StringBuffer()
      ..write('@echo off\r\n')
      ..write('cd /d "$projectPath"\r\n');

    final gt = findGameTypeById(variety);
    if (gt == null) {
      buf
        ..write('echo Unknown variety: $variety\r\n')
        ..write('pause\r\n');
      return buf.toString();
    }

    for (final cmd in gt.launchCmds) {
      final prefix = cmd.background ? 'start /min ' : '';
      // args 原样拼接，不额外加引号（registry 中的引号已按原样保留）。
      buf.write('$prefix${[cmd.exe, ...cmd.args].join(' ')}\r\n');
    }
    for (final proc in gt.serverProcessNames) {
      buf.write('taskkill /f /im $proc >nul 2>&1\r\n');
    }
    buf.write('exit\r\n');
    return buf.toString();
  }
}
