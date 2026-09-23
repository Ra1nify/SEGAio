import 'dart:async';
import 'dart:io';
import 'package:fluent_ui/fluent_ui.dart';
import 'package:path/path.dart' as p;
import '../shared/project.dart';
import '../shared/database.dart';
import '../config/registry.dart';
import '../shared/bridge/launcher_ffi.dart';

/// 单个启动实例的运行状态（主屏/副屏各一个）
class _RunState {
  _RunState(this.project, this.key, this.label);

  final Project project;
  final String key;    // '${project.id}' 或 '${project.id}#sat'
  final String label;  // 'MAIN' / 'SAT'
  int nativeId = 0;    // Rust launcher 实例 id
  Timer? pollTimer;
  bool launched = false;
  bool cmdExited = false;
  bool gameSeen = false;
  bool gameAlive = false;
  String? launchError;
  String batName = '';
  final List<String> logLines = [];
  bool logExpanded = false;
  static const _maxLog = 500;

  void addLog(String line) {
    logLines.add(line);
    if (logLines.length > _maxLog) {
      logLines.removeRange(0, logLines.length - _maxLog);
    }
  }

  void stopPolling() {
    pollTimer?.cancel();
    pollTimer = null;
  }

  void dispose() {
    stopPolling();
    if (nativeId > 0) LauncherFfi.instance.stop(nativeId);
  }

  String get statusText {
    if (!launched) return 'Idle';
    if (launchError != null) return 'Launch failed';
    if (gameAlive) return 'Running';
    if (gameSeen) return 'Ending…';
    if (cmdExited) return 'Idle';
    return 'Starting…';
  }
}

class LauncherPage extends StatefulWidget {
  final Function(int tabIndex)? onNavigate;
  const LauncherPage({super.key, this.onNavigate});

  @override
  State<LauncherPage> createState() => LauncherPageState();
}

class LauncherPageState extends State<LauncherPage> {
  List<Project> _projects = [];
  final Map<String, _RunState> _runs = {};

  @override
  void initState() {
    super.initState();
    _load();
  }

  @override
  void dispose() {
    for (final rs in _runs.values) {
      rs.dispose();
    }
    LauncherFfi.instance.disposeAll();
    super.dispose();
  }

  Future<void> _load() async {
    final loaded = await JsonDbService.loadProjects();
    if (!mounted) return;
    setState(() => _projects = loaded);
  }

  GameType? _gtOf(Project p) => findGameTypeById(p.type);

  /// 查找项目目录里的启动 bat：主 = launch.bat 或 launch_terminal.bat；副 = launch_satellite.bat
  Future<Map<String, String>> _findBats(String dir) async {
    final bats = <String, String>{};
    for (final name in ['launch.bat', 'launch_terminal.bat']) {
      final f = File(p.join(dir, name));
      if (await f.exists()) {
        bats['main'] = f.path;
        break;
      }
    }
    final sat = File(p.join(dir, 'launch_satellite.bat'));
    if (await sat.exists()) bats['sat'] = sat.path;
    return bats;
  }

  // ─────────────────────────────────────────────
  // 启动：Rust 隐藏窗口执行模板 bat（不改文件，stdin=nul 使 pause 立即通过）
  // ─────────────────────────────────────────────
  Future<void> _launch(Project project, String key, String batPath, String label) async {
    final existing = _runs[key];
    if (existing != null && !existing.cmdExited && existing.launchError == null) return;

    final rs = _RunState(project, key, label);
    _runs[key] = rs;
    setState(() {});

    rs.batName = p.basename(batPath);
    rs.addLog('> $batPath');

    final nativeId = LauncherFfi.instance.start(
      batPath,
      project.path,
      onLine: (line) {
        if (!mounted) return;
        final s = _runs[key];
        if (s == null) return;
        s.addLog(line);
        setState(() {});
      },
      onExit: (code) {
        if (!mounted) return;
        final s = _runs[key];
        if (s == null) return;
        s.cmdExited = true;
        s.addLog('[cmd exited: $code]');
        setState(() {});
      },
    );
    if (nativeId == 0) {
      rs.launchError = 'native launcher start failed';
      rs.launched = true;
      if (mounted) setState(() {});
      return;
    }
    rs.nativeId = nativeId;
    rs.launched = true;
    _startPolling(rs);
  }

  // ─────────────────────────────────────────────
  // 监听：轮询主游戏进程，退出后自动清理 daemon
  // ─────────────────────────────────────────────
  void _startPolling(_RunState rs) {
    rs.pollTimer = Timer.periodic(const Duration(milliseconds: 1500), (_) async {
      final gt = _gtOf(rs.project);
      if (gt == null || !mounted) {
        rs.stopPolling();
        return;
      }
      final alive = await _isProcRunning(gt.gameProcess);
      if (!mounted) return;

      if (alive) {
        if (!rs.gameSeen) {
          rs.gameSeen = true;
          rs.addLog('[detected game process: ${gt.gameProcess}.exe]');
        }
        rs.gameAlive = true;
        setState(() {});
      } else if (rs.gameSeen) {
        // 游戏已退出 → 清理 daemon，回到 Idle
        rs.gameAlive = false;
        await _cleanupDaemons(rs.project);
        rs.stopPolling();
        rs.addLog('[game exited, daemons cleaned]');
        if (mounted) setState(() {});
      } else if (rs.cmdExited) {
        // cmd 退出但从未检测到游戏 → 启动失败或进程名不符
        rs.stopPolling();
        rs.addLog('[cmd exited without detecting game process: ${gt.gameProcess}.exe]');
        if (mounted) setState(() {});
      }
    });
  }

  Future<bool> _isProcRunning(String procName) async {
    final exe = procName.toLowerCase().endsWith('.exe') ? procName : '$procName.exe';
    try {
      final r = await Process.run('tasklist', ['/fi', 'IMAGENAME eq $exe', '/nh']);
      // 进程名本身是 ASCII，不受本地化/乱码影响
      return r.stdout.toString().contains(exe);
    } catch (_) {
      return false;
    }
  }

  Future<void> _cleanupDaemons(Project project) async {
    final gt = _gtOf(project);
    if (gt == null) return;
    for (final proc in gt.serverProcessNames) {
      try {
        await Process.run('taskkill', ['/f', '/im', proc]);
      } catch (_) {}
    }
  }

  // ─────────────────────────────────────────────
  // 停止：强杀主游戏 + daemon + cmd
  // ─────────────────────────────────────────────
  Future<void> _stop(Project project, String key) async {
    final rs = _runs[key];
    if (rs == null) return;
    final gt = _gtOf(project);
    if (gt != null) {
      try {
        await Process.run('taskkill', ['/f', '/im', '${gt.gameProcess}.exe']);
      } catch (_) {}
    }
    await _cleanupDaemons(project);
    rs.dispose(); // 停 Rust 实例
    rs.gameAlive = false;
    rs.addLog('[stopped]');
    if (mounted) setState(() {});
  }

  // ─────────────────────────────────────────────
  // UI
  // ─────────────────────────────────────────────
  @override
  Widget build(BuildContext context) {
    final theme = FluentTheme.of(context);

    return ScaffoldPage(
      header: PageHeader(title: const Text('Launcher')),
      padding: const EdgeInsets.fromLTRB(24, 0, 24, 24),
      content: _projects.isEmpty
          ? Center(
              child: Text('No configs found. Create one in Config Management first.',
                  style: TextStyle(color: theme.typography.body?.color?.withValues(alpha: 0.6))))
          : ListView.builder(
              itemCount: _projects.length,
              itemBuilder: (context, index) {
                final project = _projects[index];
                return _buildProjectCard(project);
              },
            ),
    );
  }

  Widget _buildProjectCard(Project project) {
    return Padding(
      padding: const EdgeInsets.only(bottom: 8),
      child: Card(
        padding: EdgeInsets.zero,
        borderRadius: BorderRadius.circular(8),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            ListTile(
              title: Text('${project.name} (${project.type})',
                  style: const TextStyle(fontWeight: FontWeight.w600)),
              subtitle: Text(project.path,
                  style: FluentTheme.of(context).typography.caption,
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis),
            ),
            const Divider(size: 1),
            _buildInstanceRow(project, '${project.id}', 'MAIN', 'main'),
            if (_hasSatellite(project)) ...[
              const Divider(size: 1),
              _buildInstanceRow(project, '${project.id}#sat', 'SAT', 'sat'),
            ],
          ],
        ),
      ),
    );
  }

  bool _hasSatellite(Project project) {
    return File(p.join(project.path, 'launch_satellite.bat')).existsSync();
  }

  Widget _buildInstanceRow(Project project, String key, String label, String slot) {
    final rs = _runs[key];
    final running = rs?.gameAlive ?? false;
    final status = rs?.statusText ?? 'Idle';

    return Padding(
      padding: const EdgeInsets.fromLTRB(12, 6, 12, 6),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              SizedBox(
                width: 44,
                child: Text(label,
                    style: TextStyle(
                        fontSize: 11,
                        fontWeight: FontWeight.w700,
                        color: FluentTheme.of(context).accentColor)),
              ),
              _StatusBadge(running: running, status: status),
              const SizedBox(width: 8),
              Expanded(
                child: Text(
                  rs?.batName.isNotEmpty == true ? rs!.batName : '${slot} launch script',
                  style: FluentTheme.of(context).typography.caption,
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                ),
              ),
              Tooltip(
                message: running ? 'Already running' : 'Launch',
                child: IconButton(
                  icon: const Icon(FluentIcons.play, size: 16),
                  onPressed: running ? null : () => _onLaunch(project, key, slot, label),
                ),
              ),
              Tooltip(
                message: 'Stop',
                child: IconButton(
                  icon: const Icon(FluentIcons.stop, size: 16),
                  onPressed: running ? () => _stop(project, key) : null,
                ),
              ),
              IconButton(
                icon: Icon(rs != null && rs.logExpanded
                    ? FluentIcons.chevron_up
                    : FluentIcons.chevron_down,
                    size: 14),
                onPressed: () => setState(() {
                  final s = _runs.putIfAbsent(key, () => _RunState(project, key, label));
                  s.logExpanded = !s.logExpanded;
                }),
              ),
            ],
          ),
          if (rs != null && rs.logExpanded) ...[
            const SizedBox(height: 6),
            _buildLogPanel(rs),
          ],
        ],
      ),
    );
  }

  Future<void> _onLaunch(Project project, String key, String slot, String label) async {
    final bats = await _findBats(project.path);
    final bat = bats[slot];
    if (bat == null) {
      if (mounted) {
        displayInfoBar(context, builder: (c, close) => InfoBar(
          title: const Text('No launch script'),
          content: Text(slot == 'main'
              ? '未找到 launch.bat / launch_terminal.bat'
              : '未找到 launch_satellite.bat'),
          severity: InfoBarSeverity.warning,
        ));
      }
      return;
    }
    await _launch(project, key, bat, label);
  }

  Widget _buildLogPanel(_RunState rs) {
    return Container(
      height: 220,
      width: double.infinity,
      margin: const EdgeInsets.fromLTRB(12, 0, 12, 12),
      padding: const EdgeInsets.all(10),
      decoration: BoxDecoration(
        color: const Color(0xFF0D1117),
        borderRadius: BorderRadius.circular(6),
      ),
      child: rs.logLines.isEmpty
          ? const Text('No output yet.',
              style: TextStyle(color: Color(0xFF8B949E), fontSize: 12))
          : ListView.builder(
              reverse: true, // 最新一行显示在最底部并保持可见
              itemCount: rs.logLines.length,
              itemBuilder: (context, i) => Text(
                rs.logLines[rs.logLines.length - 1 - i],
                style: const TextStyle(
                    fontFamily: 'Consolas', fontSize: 11, color: Color(0xFFE6EDF3), height: 1.4),
              ),
            ),
    );
  }
}

class _StatusBadge extends StatelessWidget {
  final bool running;
  final String status;
  const _StatusBadge({required this.running, required this.status});

  @override
  Widget build(BuildContext context) {
    final color = running ? const Color(0xFF2EA043) : const Color(0xFF8B949E);
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 3),
      decoration: BoxDecoration(
        color: color.withValues(alpha: 0.12),
        borderRadius: BorderRadius.circular(10),
        border: Border.all(color: color.withValues(alpha: 0.4)),
      ),
      child: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          Container(width: 6, height: 6, decoration: BoxDecoration(color: color, shape: BoxShape.circle)),
          const SizedBox(width: 5),
          Text(status, style: TextStyle(fontSize: 11, color: color, fontWeight: FontWeight.w600)),
        ],
      ),
    );
  }
}
