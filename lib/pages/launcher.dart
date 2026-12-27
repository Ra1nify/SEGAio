import 'dart:async';
import 'dart:io';
import 'package:fluent_ui/fluent_ui.dart';
import 'package:path/path.dart' as p;
import '../shared/project.dart';
import '../shared/project_store.dart';
import '../config/registry.dart';
import '../shared/bridge/launcher_ffi.dart';
import '../shared/launch_scripts.dart';
import '../services/app_settings.dart';
import '../revealer/inject.dart';
import '../revealer/minor_match.dart';
import '../l10n/generated/app_localizations.dart';

/// 单个启动实例的运行状态（主屏/副屏各一个）
class _RunState {
  _RunState(this.project, this.key, this.label);

  final Project project;
  final String key; // '${project.id}' 或 '${project.id}#sat'
  final String label; // 'MAIN' / 'SAT'
  int nativeId = 0; // Rust launcher 实例 id
  Timer? pollTimer;
  // 等待首个 Revealer 数据 patch 的订阅（数据到达即触发跳转并取消）
  StreamSubscription<RevealerPatch>? revealerSub;
  Timer? navTimer;
  bool navCancelled = false;
  bool revealerPending = false;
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
    revealerSub?.cancel();
    revealerSub = null;
    navTimer?.cancel();
    navTimer = null;
    navCancelled = true;
    revealerPending = false;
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
  final ProjectStore _store = ProjectStore.instance;
  List<Project> _projects = [];
  final Map<String, _RunState> _runs = {};
  // 缓存 AppSettings 实例本身（load 带缓存返回同一实例）：设置页就地改字段后，
  // 本页重建时读到的即是最新全局值，无需等 store 通知。
  AppSettings? _globalSettings;
  bool get _globalSilent => _globalSettings?.silentLaunch ?? false;
  bool get _globalAutoRevealer => _globalSettings?.autoRevealer ?? false;

  @override
  void initState() {
    super.initState();
    _store.addListener(_onStoreChanged);
    _store.load();
    // store 可能已被其他页加载（load 幂等不再通知），先同步一次现有列表。
    _projects = List<Project>.of(_store.projects);
    _loadGlobalSettings();
  }

  @override
  void dispose() {
    _store.removeListener(_onStoreChanged);
    for (final rs in _runs.values) {
      rs.dispose();
    }
    LauncherFfi.instance.disposeAll();
    super.dispose();
  }

  void _onStoreChanged() {
    if (!mounted) return;
    setState(() => _projects = List<Project>.of(_store.projects));
    // 全局开关可能已在设置页切换：AppSettings.load() 带缓存返回同一实例，
    // 顺带 reload 一次即可拿到最新字段。
    _loadGlobalSettings();
  }

  Future<void> _loadGlobalSettings() async {
    final s = await AppSettings.load();
    if (!mounted) return;
    setState(() => _globalSettings = s);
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

  /// 确保主 bat 存在：优先用已有的 launch.bat / launch_terminal.bat，
  /// 都没有时按 registry 生成内容写入 launch.bat（不覆盖已有文件）。
  Future<String> _ensureMainBat(
    Project project, {
    void Function(String)? log,
  }) async {
    for (final name in ['launch.bat', 'launch_terminal.bat']) {
      final f = File(p.join(project.path, name));
      if (await f.exists()) return f.path;
    }
    final target = File(p.join(project.path, 'launch.bat'));
    if (!await target.exists()) {
      await target.writeAsString(
        LaunchScripts.getBatContent(project.type, project.path),
      );
      log?.call('[generated launch.bat from registry: ${target.path}]');
    }
    return target.path;
  }

  // ─────────────────────────────────────────────
  // 启动：Rust 隐藏窗口执行模板 bat（不改文件，stdin=nul 使 pause 立即通过）
  // ─────────────────────────────────────────────
  /// 返回 true 表示本次真正启动成功（nativeId>0）。
  Future<bool> _launch(
    Project project,
    String key,
    String batPath,
    String label, {
    String? extraLog,
  }) async {
    final existing = _runs[key];
    if (existing != null && !existing.cmdExited && existing.launchError == null) {
      return false;
    }

    final rs = _RunState(project, key, label);
    _runs[key] = rs;
    setState(() {});

    rs.batName = p.basename(batPath);
    if (extraLog != null) rs.addLog(extraLog);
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
      return false;
    }
    rs.nativeId = nativeId;
    rs.launched = true;
    _startPolling(rs);
    return true;
  }

  // ─────────────────────────────────────────────
  // 监听：轮询主游戏进程，退出后自动清理 daemon
  // ─────────────────────────────────────────────
  void _startPolling(_RunState rs) {
    rs.pollTimer = Timer.periodic(const Duration(milliseconds: 1500), (
      _,
    ) async {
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
        rs.revealerSub?.cancel();
        rs.navTimer?.cancel();
        rs.navTimer = null;
        rs.navCancelled = true;
        rs.revealerPending = false;
        GoRevealerBridge.instance.stop();
        await _cleanupDaemons(rs.project);
        rs.stopPolling();
        rs.addLog('[game exited, daemons cleaned]');
        if (mounted) setState(() {});
      } else if (rs.cmdExited) {
        // cmd 退出但从未检测到游戏 → 启动失败或进程名不符
        rs.stopPolling();
        rs.addLog(
          '[cmd exited without detecting game process: ${gt.gameProcess}.exe]',
        );
        if (mounted) setState(() {});
      }
    });
  }

  Future<bool> _isProcRunning(String procName) async {
    final exe = procName.toLowerCase().endsWith('.exe')
        ? procName
        : '$procName.exe';
    try {
      final r = await Process.run('tasklist', [
        '/fi',
        'IMAGENAME eq $exe',
        '/nh',
      ]);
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
    rs.revealerSub?.cancel();
    rs.navTimer?.cancel();
    rs.navTimer = null;
    rs.navCancelled = true;
    rs.revealerPending = false;
    GoRevealerBridge.instance.stop();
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
    return ScaffoldPage(
      header: PageHeader(title: const Text('Launcher')),
      padding: const EdgeInsets.fromLTRB(24, 0, 24, 24),
      content: _projects.isEmpty
          ? Center(
              child: Column(
                mainAxisSize: MainAxisSize.min,
                children: [
                  const Icon(FluentIcons.game, size: 48),
                  const SizedBox(height: 12),
                  const Text('还没有配置'),
                  const SizedBox(height: 12),
                  FilledButton(
                    onPressed: () => widget.onNavigate?.call(1),
                    child: const Text('创建第一个配置'),
                  ),
                ],
              ),
            )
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
    final effSilent = project.effectiveSilentLaunch(_globalSilent);
    final effAuto = project.effectiveAutoRevealer(_globalAutoRevealer);
    final badgeParts = <String>[];
    if (effSilent != _globalSilent) {
      badgeParts.add(
        project.silentLaunchOverride == true ? '静默: 本项目开' : '静默: 本项目关',
      );
    } else if (effSilent) {
      badgeParts.add('静默: 全局开');
    }
    if (effAuto != _globalAutoRevealer) {
      badgeParts.add(
        project.autoRevealerOverride == true
            ? '伴随 Revealer: 本项目开'
            : '伴随 Revealer: 本项目关',
      );
    } else if (effAuto) {
      badgeParts.add('伴随 Revealer: 全局开');
    }
    final badgeText = badgeParts.isEmpty ? null : badgeParts.join('  ·  ');
    return Padding(
      padding: const EdgeInsets.only(bottom: 8),
      child: Card(
        padding: EdgeInsets.zero,
        borderRadius: BorderRadius.circular(8),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            ListTile(
              title: Text(
                '${project.name} (${project.type})',
                style: const TextStyle(fontWeight: FontWeight.w600),
              ),
              subtitle: Text(
                project.path,
                style: FluentTheme.of(context).typography.caption,
                maxLines: 1,
                overflow: TextOverflow.ellipsis,
              ),
            ),
            if (badgeText != null)
              Padding(
                padding: const EdgeInsets.fromLTRB(16, 0, 16, 4),
                child: Text(
                  badgeText,
                  style: FluentTheme.of(context).typography.caption,
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                ),
              ),
            const Divider(size: 1),
            _buildInstanceRow(project, project.id, 'MAIN', 'main'),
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

  Widget _buildInstanceRow(
    Project project,
    String key,
    String label,
    String slot,
  ) {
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
                child: Text(
                  label,
                  style: TextStyle(
                    fontSize: 11,
                    fontWeight: FontWeight.w700,
                    color: FluentTheme.of(context).accentColor,
                  ),
                ),
              ),
              _StatusBadge(running: running, status: status),
              const SizedBox(width: 8),
              Expanded(
                child: Text(
                  rs?.batName.isNotEmpty == true
                      ? rs!.batName
                      : '$slot launch script',
                  style: FluentTheme.of(context).typography.caption,
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                ),
              ),
              Tooltip(
                message: running ? 'Already running' : 'Launch',
                child: IconButton(
                  icon: const Icon(FluentIcons.play, size: 16),
                  onPressed: running
                      ? null
                      : () => _onLaunch(project, key, slot, label),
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
                icon: Icon(
                  rs != null && rs.logExpanded
                      ? FluentIcons.chevron_up
                      : FluentIcons.chevron_down,
                  size: 14,
                ),
                onPressed: () => setState(() {
                  final s = _runs.putIfAbsent(
                    key,
                    () => _RunState(project, key, label),
                  );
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

  Future<void> _onLaunch(
    Project project,
    String key,
    String slot,
    String label,
  ) async {
    final bats = await _findBats(project.path);
    var bat = bats[slot];
    String? generatedLog;
    if (bat == null && slot == 'main') {
      // 主 bat 缺失时按 registry 生成；卫星脚本无法从单机 launchCmds 推导，不生成。
      bat = await _ensureMainBat(project, log: (line) => generatedLog = line);
    }
    if (bat == null) {
      if (mounted) {
        displayInfoBar(
          context,
          builder: (c, close) => InfoBar(
            title: const Text('No launch script'),
            content: const Text('未找到 launch_satellite.bat'),
            severity: InfoBarSeverity.warning,
          ),
        );
      }
      return;
    }
    if (!mounted) return;
    final loc = AppLocalizations.of(context)!;
    final batPath = bat;

    final settings = await AppSettings.load();
    if (!mounted) return;
    final effectiveSilent = project.effectiveSilentLaunch(
      settings.silentLaunch,
    );
    final effectiveAuto = project.effectiveAutoRevealer(settings.autoRevealer);
    var auto = effectiveAuto;

    if (!effectiveSilent) {
      var dialogAuto = effectiveAuto;
      var dialogSilent = false;
      final confirmed = await showDialog<bool>(
        context: context,
        builder: (ctx) => StatefulBuilder(
          builder: (ctx, setDialogState) => ContentDialog(
            title: Text(loc.launchConfirmTitle),
            content: Column(
              mainAxisSize: MainAxisSize.min,
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(batPath),
                const SizedBox(height: 12),
                Checkbox(
                  checked: dialogAuto,
                  onChanged: (v) =>
                      setDialogState(() => dialogAuto = v ?? false),
                  content: Text(loc.launchConfirmRevealer),
                ),
                Checkbox(
                  checked: dialogSilent,
                  onChanged: (v) =>
                      setDialogState(() => dialogSilent = v ?? false),
                  content: Text(loc.launchConfirmSilent),
                ),
              ],
            ),
            actions: [
              Button(
                child: const Text('Cancel'),
                onPressed: () => Navigator.pop(ctx, false),
              ),
              FilledButton(
                onPressed: () => Navigator.pop(ctx, true),
                child: const Text('Launch'),
              ),
            ],
          ),
        ),
      );
      if (confirmed != true || !mounted) return;
      auto = dialogAuto;
      var changed = false;
      if (dialogSilent) {
        project.silentLaunchOverride = true;
        changed = true;
      }
      if (auto != effectiveAuto) {
        project.autoRevealerOverride = auto;
        changed = true;
      }
      if (changed) {
        await _store.save();
        if (!mounted) return;
      }
    }

    final started = await _launch(
      project,
      key,
      batPath,
      label,
      extraLog: generatedLog,
    );
    if (!started || !mounted) return;
    if (!auto) return;

    final rs = _runs[key];
    if (rs == null) return;
    final match = await MinorMatcher.matchForProject(project);
    if (!mounted) return;
    if (match == null) {
      rs.addLog('[revealer] match failed, skip');
      displayInfoBar(
        context,
        builder: (c, close) => InfoBar(
          title: Text(loc.revealer),
          content: Text(loc.revealerMatchFailed),
          severity: InfoBarSeverity.error,
        ),
      );
      setState(() {});
      return;
    }
    rs.revealerPending = true;
    // 立即启动 bridge：Rust 轮询线程自带等待/重连（OpenFileMapping 失败时
    // 每轮重试），不需要 30s 定时空等；页面跳转改为首个数据 patch 触发。
    GoRevealerBridge.instance.start(
      RevealerConfig(
        variety: match.variety,
        majorType: match.family,
        minorType: match.minor,
      ),
    );
    rs.addLog('[revealer] waiting for shared memory (${match.minor})');
    late final StreamSubscription<RevealerPatch> sub;
    sub = GoRevealerBridge.instance.patches.listen((patch) {
      if (patch.chusanRaw == null &&
          patch.mu3Raw == null &&
          patch.mai2Raw == null) {
        return;
      }
      sub.cancel();
      rs.revealerSub = null;
      if (!mounted) return;
      rs.revealerPending = false;
      rs.addLog('[revealer] data detected (${match.minor})');
      rs.navCancelled = false;
      rs.navTimer?.cancel();
      displayInfoBar(
        context,
        duration: const Duration(seconds: 5),
        builder: (c, close) => InfoBar(
          title: const Text('Revealer 已开始读取'),
          content: const Text('5 秒后切换到 Revealer 页'),
          severity: InfoBarSeverity.info,
          onClose: () {
            rs.navCancelled = true;
            close();
          },
          action: FilledButton(
            onPressed: () {
              rs.navCancelled = true;
              rs.navTimer?.cancel();
              rs.navTimer = null;
              close();
              widget.onNavigate?.call(2);
            },
            child: const Text('查看'),
          ),
        ),
      );
      rs.navTimer = Timer(const Duration(seconds: 5), () {
        if (!rs.navCancelled && mounted) widget.onNavigate?.call(2);
        rs.navTimer = null;
      });
      setState(() {});
    });
    rs.revealerSub = sub;
    setState(() {});
  }

  Widget _buildLogPanel(_RunState rs) {
    final logHeight = (MediaQuery.of(context).size.height * 0.4).clamp(
      200.0,
      420.0,
    );
    final isDark = FluentTheme.of(context).brightness == Brightness.dark;
    // 终端例外：日志面板需要固定终端配色，仅此一处允许自定义色值，
    // 随主题亮度在 GitHub dark/light 两组常量间切换。
    final bg = isDark ? const Color(0xFF0D1117) : const Color(0xFFF6F8FA);
    final fg = isDark ? const Color(0xFFE6EDF3) : const Color(0xFF1F2328);
    final sub = isDark ? const Color(0xFF8B949E) : const Color(0xFF59636E);
    return Container(
      height: logHeight,
      width: double.infinity,
      margin: const EdgeInsets.fromLTRB(12, 0, 12, 12),
      padding: const EdgeInsets.all(10),
      decoration: BoxDecoration(
        color: bg,
        borderRadius: BorderRadius.circular(6),
      ),
      child: rs.logLines.isEmpty
          ? Text('No output yet.', style: TextStyle(color: sub, fontSize: 12))
          : ListView.builder(
              reverse: true, // 最新一行显示在最底部并保持可见
              itemCount: rs.logLines.length,
              itemBuilder: (context, i) => Text(
                rs.logLines[rs.logLines.length - 1 - i],
                style: TextStyle(
                  fontFamily: 'Consolas',
                  fontSize: 11,
                  color: fg,
                  height: 1.4,
                ),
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
    // 运行态用 fluent 语义绿；非运行用次要文本色（subtleFill 为填充色，
    // 近透明，不适合文本/圆点）。theme 每帧取 resources，不用 const。
    final theme = FluentTheme.of(context);
    final color = running
        ? Colors.green.normal
        : theme.resources.textFillColorSecondary;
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
          Container(
            width: 6,
            height: 6,
            decoration: BoxDecoration(color: color, shape: BoxShape.circle),
          ),
          const SizedBox(width: 5),
          Text(
            status,
            style: TextStyle(
              fontSize: 11,
              color: color,
              fontWeight: FontWeight.w600,
            ),
          ),
        ],
      ),
    );
  }
}
