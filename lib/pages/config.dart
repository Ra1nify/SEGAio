import 'dart:async';
import 'dart:io';
import 'package:fluent_ui/fluent_ui.dart';
import 'package:flutter/services.dart';
import 'package:path/path.dart' as p;
import 'package:url_launcher/url_launcher.dart';
import '../shared/project.dart';
import '../shared/project_store.dart';
import '../shared/ini_reader.dart';
import '../shared/app_paths.dart';
import '../config/registry.dart';
import '../config/field_tooltips.dart';
import '../services/segatools_updater.dart';
import '../services/app_settings.dart';
import '../shared/ini_writer.dart';
import '../config/modify_page.dart';
import 'dialogs.dart';
import 'import_dialog.dart';

class ConfigPage extends StatefulWidget {
  final String title;
  final Function(Project)? onProjectCreated;

  const ConfigPage({
    super.key,
    required this.title,
    this.onProjectCreated,
  });

  @override
  State<ConfigPage> createState() => _ConfigPageState();
}

class _ConfigPageState extends State<ConfigPage> {
  final ProjectStore _store = ProjectStore.instance;
  List<Project> _projects = [];
  Project? _selectedProject;
  String? _testVariety; // 非 null 时进入「测试配置页」
  bool _isSaving = false;
  String _searchKeyword = "";
  Timer? _dirtyTimer;
  bool _dirtyShown = false;
  final GlobalKey<ModifyPageState> _modifyKey = GlobalKey<ModifyPageState>();
  final TextEditingController _searchController = TextEditingController();

  /// 测试工作目录: {dataDir}/test/variety/
  String get _testWorkDir =>
      _testVariety == null ? '' : p.join(AppPaths.dataDir, 'test', _testVariety!);

  /// 测试导出文件: {dataDir}/test/VARIETY_TEST.ini
  String get _testIniPath => _testVariety == null
      ? ''
      : p.join(AppPaths.dataDir, 'test', '${_testVariety!}_TEST.ini');

  @override
  void initState() {
    super.initState();
    _store.addListener(_onStoreChanged);
    _store.load();
    // store 可能已被其他页加载（load 幂等不再通知），先同步一次现有列表。
    _projects = List<Project>.of(_store.projects);
  }

  @override
  void dispose() {
    _store.removeListener(_onStoreChanged);
    _stopDirtyTimer();
    _searchController.dispose();
    super.dispose();
  }

  void _onStoreChanged() {
    if (!mounted) return;
    setState(() => _projects = List<Project>.of(_store.projects));
  }

  void _startDirtyTimer() {
    _dirtyTimer?.cancel();
    _dirtyTimer = Timer.periodic(const Duration(milliseconds: 700), (_) {
      final st = _modifyKey.currentState;
      if (st == null) return;
      st.captureBaselineIfReady();
      final dirty = st.isDirty;
      if (dirty != _dirtyShown && mounted) {
        setState(() => _dirtyShown = dirty);
      }
    });
  }

  void _stopDirtyTimer() {
    _dirtyTimer?.cancel();
    _dirtyTimer = null;
  }

  /// 离开守卫：未保存修改时三选一（保存并离开 / 放弃修改 / 取消）。
  /// [saveFn] 为当前页（详情/测试）的保存函数；保存后重新检查脏状态，
  /// 仅当不再脏时才允许离开。
  Future<bool> _confirmDiscardIfDirty(
      {required Future<void> Function() saveFn}) async {
    final st = _modifyKey.currentState;
    if (st == null || !st.isDirty) return true;
    st.captureBaselineIfReady();
    if (!st.isDirty) return true;
    final r = await showDialog<String>(
      context: context,
      builder: (ctx) => ContentDialog(
        title: const Text('未保存的修改'),
        content: const Text('离开前如何处理未保存的修改？'),
        actions: [
          Button(
            child: const Text('取消'),
            onPressed: () => Navigator.pop(ctx, 'cancel'),
          ),
          Button(
            child: const Text('放弃修改'),
            onPressed: () => Navigator.pop(ctx, 'discard'),
          ),
          FilledButton(
            child: const Text('保存并离开'),
            onPressed: () => Navigator.pop(ctx, 'save'),
          ),
        ],
      ),
    );
    if (r == null || r == 'cancel') return false;
    if (r == 'discard') return true;
    if (r == 'save') {
      await saveFn();
      if (!mounted) return false;
      final st2 = _modifyKey.currentState;
      if (st2 == null) return true;
      st2.captureBaselineIfReady();
      return !st2.isDirty;
    }
    return false;
  }

  /// RELOAD 前守卫：脏时两按钮确认（放弃并重新加载 / 取消）。
  Future<void> _handleReload() async {
    final st = _modifyKey.currentState;
    if (st == null) return;
    if (st.isDirty) {
      st.captureBaselineIfReady();
    }
    if (st.isDirty) {
      final r = await showDialog<String>(
        context: context,
        builder: (ctx) => ContentDialog(
          title: const Text('未保存的修改'),
          content: const Text('重新加载将放弃未保存的修改，确定继续？'),
          actions: [
            Button(
              child: const Text('取消'),
              onPressed: () => Navigator.pop(ctx, 'cancel'),
            ),
            FilledButton(
              child: const Text('放弃并重新加载'),
              onPressed: () => Navigator.pop(ctx, 'discard'),
            ),
          ],
        ),
      );
      if (r != 'discard' || !mounted) return;
    }
    _modifyKey.currentState?.reloadData();
  }

  Future<void> _handleGlobalSave() async {
    setState(() => _isSaving = true);
    try {
      final bool ok = await _modifyKey.currentState?.triggerSaveAll() ?? false;
      if (mounted && ok) {
        displayInfoBar(context, builder: (c, close) => const InfoBar(
          title: Text('Saved'),
          content: Text('Synced'),
          severity: InfoBarSeverity.success,
        ));
      }
    } finally {
      if (mounted) setState(() => _isSaving = false);
    }
  }

  /// 弹窗：选择种类并进入测试配置页
  void _showTestDialog() {
    String selectedType = sortedGameTypes.first.id;
    showDialog(
      context: context,
      builder: (ctx) => StatefulBuilder(
        builder: (ctx, setSt) {
          final exportPath = p.join(AppPaths.dataDir, 'test', '${selectedType}_TEST.ini');
          return ContentDialog(
            title: const Text('Open Test Config'),
            content: Column(
              mainAxisSize: MainAxisSize.min,
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                InfoLabel(
                  label: 'VARIETY',
                  child: ComboBox<String>(
                    isExpanded: true,
                    value: selectedType,
                    items: sortedGameTypes.map((gt) => ComboBoxItem(value: gt.id, child: Text(gt.label))).toList(),
                    onChanged: (v) { if (v != null) setSt(() => selectedType = v); },
                  ),
                ),
                const SizedBox(height: 12),
                Text('进入后将直接编辑测试配置，保存时导出到：', style: TextStyle(fontSize: 12)),
                const SizedBox(height: 4),
                Text(exportPath,
                    style: TextStyle(fontSize: 12, color: FluentTheme.of(ctx).accentColor)),
              ],
            ),
            actions: [
              Button(child: const Text('Cancel'), onPressed: () => Navigator.pop(ctx)),
              FilledButton(
                onPressed: () async {
                  Navigator.pop(ctx);
                  await _openTestVariety(selectedType);
                },
                child: const Text('Open'),
              ),
            ],
          );
        },
      ),
    );
  }

  /// 进入测试配置页：同步 data/test/VARIETY_TEST.ini 到工作副本（不存在则从模板生成）
  Future<void> _openTestVariety(String type) async {
    try {
      final testRoot = p.join(AppPaths.dataDir, 'test');
      final workDir = p.join(testRoot, type);
      final workIni = p.join(workDir, 'segatools.ini');
      final exportPath = p.join(testRoot, '${type}_TEST.ini');
      await Directory(workDir).create(recursive: true);
      if (await File(exportPath).exists()) {
        await File(exportPath).copy(workIni);
      } else if (!await File(workIni).exists()) {
        final template = await SegatoolsUpdater.getTemplateIni(type);
        await File(workIni).writeAsString(template ?? '[vfs]\namfs=\noption=\nappdata=\n');
      }
      if (!mounted) return;
      setState(() {
        _testVariety = type;
        _selectedProject = null;
        _searchKeyword = "";
        _dirtyShown = false;
        _searchController.clear();
      });
      _startDirtyTimer();
    } catch (e) {
      if (mounted) {
        displayInfoBar(context, builder: (c, close) => InfoBar(
          title: const Text('Failed to open test config'),
          content: Text(e.toString()),
          severity: InfoBarSeverity.error,
        ));
      }
    }
  }

  /// 保存测试配置：写入工作副本后导出到 data/test/VARIETY_TEST.ini
  Future<void> _handleTestSave() async {
    setState(() => _isSaving = true);
    try {
      final bool ok = await _modifyKey.currentState?.triggerSaveAll() ?? false;
      if (ok && mounted) {
        await File(p.join(_testWorkDir, 'segatools.ini')).copy(_testIniPath);
        if (!mounted) return;
        displayInfoBar(context, builder: (c, close) => InfoBar(
          title: const Text('Exported'),
          content: Text('Saved to $_testIniPath'),
          severity: InfoBarSeverity.success,
        ));
      }
    } catch (e) {
      if (mounted) {
        displayInfoBar(context, builder: (c, close) => InfoBar(
        title: const Text('Export failed'),
        content: Text(e.toString()),
        severity: InfoBarSeverity.error,
      ));
      }
    } finally {
      if (mounted) setState(() => _isSaving = false);
    }
  }

  Future<void> _handleToggleRelative(Project project) async {
    final toRelative = !project.isGlobalRelative;
    final iniPath = p.join(project.path, 'segatools.ini');
    final iniFile = File(iniPath);

    if (await iniFile.exists()) {
      final ini = await IniReader.load(project.path);
      if (ini != null) {
        final convertedConfig = <String, Map<String, String>>{};
        for (final section in ini.sections) {
          final values = <String, String>{};
          for (final entry in section.values.entries) {
            final converted = _convertPath(entry.value, project.path, toRelative);
            if (converted != entry.value) {
              debugPrint('[Toggle] ${section.name}.${entry.key}: ${entry.value} → $converted');
            }
            values[entry.key] = converted;
          }
          convertedConfig[section.name] = values;
        }
        await IniWriter.save(project.path, convertedConfig);
      }
    }

    project.isGlobalRelative = toRelative;
    await _store.save();
    if (mounted) setState(() {});
  }

  /// 将路径在绝对/相对之间转换。非路径值原样返回。
  String _convertPath(String value, String projectPath, bool toRelative) {
    if (toRelative) {
      // 绝对 → 相对
      if (p.isAbsolute(value)) {
        return p.relative(value, from: projectPath);
      }
    } else {
      // 相对 → 绝对
      if (!p.isAbsolute(value) &&
          (value.contains('\\') || value.contains('/'))) {
        final abs = p.normalize(p.join(projectPath, value));
        if (abs != value) return abs;
      }
    }
    return value;
  }

  void _handleProjectCreated(Project newProject) async {
    await _store.add(newProject);
    if (widget.onProjectCreated != null) {
      widget.onProjectCreated!(newProject);
    }
  }

  /// 重跑 Setup：全量覆盖解压（含 segatools.ini 与 dll/inject 文件）。
  /// 解压本身已含 zip 内 ini 模板，故不再单独写 segatools.ini。
  Future<void> _handleRunSetup(Project project) async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (ctx) => ContentDialog(
        title: const Text('重跑 Setup（覆盖）'),
        content: const Text('将全量覆盖目标目录中的文件，包括 segatools.ini 与 dll/inject 文件。Continue?'),
        actions: [
          Button(child: const Text('Cancel'), onPressed: () => Navigator.pop(ctx, false)),
          FilledButton(onPressed: () => Navigator.pop(ctx, true), child: const Text('Overwrite')),
        ],
      ),
    );
    if (confirmed != true || !mounted) return;
    try {
      await ImportDialog.extractVariety(project.type, project.path,
          setup: true);
      if (mounted) {
        displayInfoBar(context, builder: (c, close) => const InfoBar(
          title: Text('Setup'),
          content: Text('segatools has been overwritten.'),
          severity: InfoBarSeverity.success,
        ));
        if (_selectedProject?.id == project.id) {
          _modifyKey.currentState?.reloadData();
        }
      }
    } catch (e) {
      if (mounted) {
        displayInfoBar(context, builder: (c, close) => InfoBar(
        title: const Text('Failed'), content: Text(e.toString()), severity: InfoBarSeverity.error));
      }
    }
  }

  Future<void> _handleToggleSilentLaunch(Project project) async {
    final s = await AppSettings.load();
    final eff = project.effectiveSilentLaunch(s.silentLaunch);
    project.silentLaunchOverride = !eff;
    await _store.save();
    if (mounted) setState(() {});
  }

  Future<void> _handleToggleAutoRevealer(Project project) async {
    final s = await AppSettings.load();
    final eff = project.effectiveAutoRevealer(s.autoRevealer);
    project.autoRevealerOverride = !eff;
    await _store.save();
    if (mounted) setState(() {});
  }

  Future<void> _handleResetSetup(Project project) async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (ctx) => ContentDialog(
        title: const Text('Reset to Default'),
        content: const Text('This will OVERWRITE segatools.ini with the default template. Continue?'),
        actions: [
          Button(child: const Text('Cancel'), onPressed: () => Navigator.pop(ctx, false)),
          FilledButton(onPressed: () => Navigator.pop(ctx, true), child: const Text('Overwrite')),
        ],
      ),
    );
    if (confirmed != true || !mounted) return;
    try {
      final template = await SegatoolsUpdater.getTemplateIni(project.type);
      if (template == null) throw Exception('Template not found in segatools.zip for ${project.type}');
      final iniFile = File(p.join(project.path, 'segatools.ini'));
      await iniFile.writeAsString(template);
      if (mounted) {
        displayInfoBar(context, builder: (c, close) => const InfoBar(
          title: Text('Reset'),
          content: Text('segatools.ini has been reset to default template.'),
          severity: InfoBarSeverity.success,
        ));
        _modifyKey.currentState?.reloadData();
      }
    } catch (e) {
      if (mounted) {
        displayInfoBar(context, builder: (c, close) => InfoBar(
        title: Text('Failed'), content: Text(e.toString()), severity: InfoBarSeverity.error));
      }
    }
  }

  Future<void> _openFolder(String path) async {
    final Uri uri = Uri.file(path);
    if (!await launchUrl(uri)) {
      if (mounted) {
        displayInfoBar(context, builder: (c, close) => const InfoBar(
          title: Text('Unable to open the path'),
          severity: InfoBarSeverity.error,
        ));
      }
    }
  }

  /// AutoSuggestBox 建议集（build 时按当前 GameType 生成）：各 section 的
  /// displayLabel（如 [vfs]）加 fieldTooltips 中以该 section 为前缀的字段名
  /// 后半段（key 形如 'vfs.amfs'，取 '.' 后半），去重排序。
  List<AutoSuggestBoxItem<String>> _searchSuggestionsFor(GameType? gt) {
    if (gt == null) return const [];
    final values = <String>{};
    for (final s in gt.sections) {
      values.add(s.displayLabel);
      final prefix = '${s.name}.';
      for (final key in fieldTooltips.keys) {
        if (key.startsWith(prefix)) {
          values.add(key.substring(prefix.length));
        }
      }
    }
    final sorted = values.toList()..sort();
    return [
      for (final v in sorted) AutoSuggestBoxItem<String>(value: v, label: v),
    ];
  }

  /// 详情页/测试页共用的搜索框：复用现有 _searchController 与清除逻辑。
  /// AutoSuggestBox 无 suffix/textEditingController 参数：控制器用 controller，
  /// 原 suffix 对应 trailingIcon；并关掉其自带清除按钮以免双清除按钮。
  Widget _buildSearchBox(List<AutoSuggestBoxItem<String>> suggestions) {
    return ConstrainedBox(
      constraints: const BoxConstraints(maxWidth: 200, minWidth: 80),
      child: AutoSuggestBox<String>(
        items: suggestions,
        controller: _searchController,
        placeholder: 'Search...',
        clearButtonEnabled: false,
        trailingIcon: _searchKeyword.isEmpty
            ? const Padding(
                padding: EdgeInsets.symmetric(horizontal: 8),
                child: Icon(FluentIcons.search, size: 14))
            : IconButton(
                icon: const Icon(FluentIcons.clear, size: 10),
                onPressed: () => setState(() {
                  _searchController.clear();
                  _searchKeyword = "";
                }),
              ),
        onChanged: (text, reason) => setState(() => _searchKeyword = text),
        onSelected: (item) =>
            setState(() => _searchKeyword = item.value ?? item.label),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    final theme = FluentTheme.of(context);

    if (_testVariety != null) {
      return _buildTestPage(theme);
    }

    if (_selectedProject != null) {
      return ScaffoldPage(
        header: PageHeader(
          leading: Padding(
            padding: const EdgeInsets.symmetric(horizontal: 12.0),
            child: IconButton(
              icon: const Icon(FluentIcons.back),
              onPressed: () async {
                if (await _confirmDiscardIfDirty(
                    saveFn: _handleGlobalSave)) {
                  if (!mounted) return;
                  _stopDirtyTimer();
                  setState(() {
                    _selectedProject = null;
                    _searchKeyword = "";
                    _dirtyShown = false;
                    _searchController.clear();
                  });
                }
              },
            ),
          ),
          title: Row(
            mainAxisSize: MainAxisSize.min,
            children: [
              Flexible(
                child: Text(
                  _selectedProject!.name,
                  overflow: TextOverflow.ellipsis,
                  maxLines: 1,
                  style: const TextStyle(fontWeight: FontWeight.w600),
                ),
              ),
              if (_dirtyShown) ...[
                const SizedBox(width: 8),
                Container(
                  width: 8,
                  height: 8,
                  decoration: BoxDecoration(
                    color: Colors.orange,
                    shape: BoxShape.circle,
                  ),
                ),
                const SizedBox(width: 4),
                Text(
                  '未保存',
                  style: TextStyle(
                    fontSize: 12,
                    color: Colors.orange,
                    fontWeight: FontWeight.w600,
                  ),
                ),
              ],
              const SizedBox(width: 12),
              Flexible(
                child: _buildSearchBox(_searchSuggestionsFor(
                    findGameTypeById(_selectedProject!.type))),
              ),
            ],
          ),
          commandBar: CommandBar(
            mainAxisAlignment: MainAxisAlignment.end,
            primaryItems: [
              CommandBarButton(
                icon: const Icon(FluentIcons.refresh),
                label: const Text('RELOAD'),
                onPressed: _handleReload,
              ),
              const CommandBarSeparator(),
              CommandBarButton(
                icon: _isSaving
                    ? const SizedBox(
                        width: 16,
                        height: 16,
                        child: ProgressRing(strokeWidth: 2))
                    : const Icon(FluentIcons.save),
                label: const Text('SAVE'),
                onPressed: _isSaving ? null : _handleGlobalSave,
              ),
            ],
          ),
        ),
        content: CallbackShortcuts(
          bindings: {
            SingleActivator(LogicalKeyboardKey.keyS, control: true): () {
              if (!_isSaving) {
                _handleGlobalSave();
              }
            },
          },
          child: Focus(
            autofocus: true,
            child: Padding(
              padding: const EdgeInsets.symmetric(horizontal: 24.0),
              child: Column(
                children: [
                  Expanded(
                    child: Card(
                      padding: EdgeInsets.zero,
                      borderRadius: BorderRadius.circular(8),
                      child: Center(
                        child: ConstrainedBox(
                          constraints: const BoxConstraints(maxWidth: 960),
                          child: ModifyPage(
                            key: _modifyKey,
                            projectPath: _selectedProject!.path,
                            gameType: _selectedProject!.type,
                            searchKeyword: _searchKeyword,
                            isGlobalRelative:
                                _selectedProject!.isGlobalRelative,
                          ),
                        ),
                      ),
                    ),
                  ),
                  const SizedBox(height: 12),
                  _buildBottomBar(_selectedProject!, theme),
                  const SizedBox(height: 12),
                ],
              ),
            ),
          ),
        ),
      );
    }

    return ScaffoldPage(
      header: PageHeader(
        title: Text(widget.title),
        commandBar: Row(
          mainAxisSize: MainAxisSize.min,
          children: [
            Button(
              onPressed: () => ImportDialog.showLoad(
                context: context,
                currentProjects: _projects,
                onSuccess: _handleProjectCreated,
              ),
              child: const Row(
                mainAxisSize: MainAxisSize.min,
                children: [
                  Icon(FluentIcons.download, size: 14),
                  SizedBox(width: 8),
                  Text('加载 segatools'),
                ],
              ),
            ),
            const SizedBox(width: 8),
            Button(
              onPressed: _showTestDialog,
              child: const Row(
                mainAxisSize: MainAxisSize.min,
                children: [
                  Icon(FluentIcons.test_beaker, size: 14),
                  SizedBox(width: 8),
                  Text('Test'),
                ],
              ),
            ),
            const SizedBox(width: 8),
            FilledButton(
              child: const Row(
                mainAxisSize: MainAxisSize.min,
                children: [
                  Icon(FluentIcons.add),
                  SizedBox(width: 8),
                  Text('Create'),
                ],
              ),
              onPressed: () => ImportDialog.show(
                context: context,
                currentProjects: _projects,
                onSuccess: _handleProjectCreated,
              ),
            ),
          ],
        ),
      ),
      content: Center(
        child: ConstrainedBox(
          constraints: const BoxConstraints(maxWidth: 960),
          child: _projects.isEmpty
              ? Center(
                  child: Column(
                    mainAxisSize: MainAxisSize.min,
                    children: [
                      const Icon(FluentIcons.game, size: 48),
                      const SizedBox(height: 12),
                      const Text('还没有配置'),
                      const SizedBox(height: 12),
                      Row(
                        mainAxisSize: MainAxisSize.min,
                        children: [
                          Button(
                            onPressed: () => ImportDialog.showLoad(
                              context: context,
                              currentProjects: _projects,
                              onSuccess: _handleProjectCreated,
                            ),
                            child: const Row(
                              mainAxisSize: MainAxisSize.min,
                              children: [
                                Icon(FluentIcons.download, size: 14),
                                SizedBox(width: 8),
                                Text('加载 segatools'),
                              ],
                            ),
                          ),
                          const SizedBox(width: 8),
                          FilledButton(
                            child: const Row(
                              mainAxisSize: MainAxisSize.min,
                              children: [
                                Icon(FluentIcons.add),
                                SizedBox(width: 8),
                                Text('Create'),
                              ],
                            ),
                            onPressed: () => ImportDialog.show(
                              context: context,
                              currentProjects: _projects,
                              onSuccess: _handleProjectCreated,
                            ),
                          ),
                        ],
                      ),
                    ],
                  ),
                )
              : ListView.builder(
                  padding: const EdgeInsets.symmetric(
                      horizontal: 24.0, vertical: 8.0),
        itemCount: _projects.length,
        itemBuilder: (context, index) {
          final item = _projects[index];
          return Padding(
            padding: const EdgeInsets.only(bottom: 8.0),
            child: Card(
              padding: EdgeInsets.zero,
              borderRadius: BorderRadius.circular(8),
              child: ListTile(
                onPressed: () {
                  setState(() {
                    _selectedProject = item;
                    _dirtyShown = false;
                  });
                  _startDirtyTimer();
                },
                title: Text(
                  item.name,
                  style: const TextStyle(fontWeight: FontWeight.bold),
                ),
                subtitle: Text(
                  "${item.type.toUpperCase()} | ${item.path}",
                  style: theme.typography.caption,
                ),
                trailing: SizedBox(
                  width: 32,
                  child: Builder(
                    builder: (context) {
                      final flyoutController = FlyoutController();
                      return FlyoutTarget(
                        controller: flyoutController,
                        child: IconButton(
                          icon: const Icon(FluentIcons.more, size: 16),
                          onPressed: () async {
                            final settings = await AppSettings.load();
                            if (!context.mounted) return;
                            String silentLabel() {
                              if (item.silentLaunchOverride == null) {
                                return '静默启动（全局${settings.silentLaunch ? '开' : '关'}）';
                              }
                              return item.silentLaunchOverride!
                                  ? '静默启动（本项目开）'
                                  : '静默启动（本项目关）';
                            }

                            String revealerLabel() {
                              if (item.autoRevealerOverride == null) {
                                return '伴随 Revealer（全局${settings.autoRevealer ? '开' : '关'}）';
                              }
                              return item.autoRevealerOverride!
                                  ? '伴随 Revealer（本项目开）'
                                  : '伴随 Revealer（本项目关）';
                            }

                            flyoutController.showFlyout<void>(
                              builder: (context) => MenuFlyout(
                                items: [
                                  MenuFlyoutItem(
                                    text: const Text('删除'),
                                    onPressed: () {
                                      ProjectDialogs.confirmDelete(
                                        context: context,
                                        project: item,
                                        onConfirm: (deleteIni) async {
                                          if (deleteIni) {
                                            final iniFile = File(p.join(item.path, 'segatools.ini'));
                                            if (await iniFile.exists()) await iniFile.delete();
                                          }
                                          await _store.removeById(item.id);
                                        },
                                      );
                                    },
                                  ),
                                  MenuFlyoutItem(
                                    text: const Text('重设为默认值'),
                                    onPressed: () {
                                      _handleResetSetup(item);
                                    },
                                  ),
                                  MenuFlyoutItem(
                                    text: Text(item.isGlobalRelative ? '切换为绝对路径' : '切换为相对路径'),
                                    onPressed: () {
                                      _handleToggleRelative(item);
                                    },
                                  ),
                                  MenuFlyoutItem(
                                    text: const Text('重跑 Setup（覆盖）'),
                                    onPressed: () {
                                      _handleRunSetup(item);
                                    },
                                  ),
                                  MenuFlyoutItem(
                                    text: Text(silentLabel()),
                                    onPressed: () {
                                      _handleToggleSilentLaunch(item);
                                    },
                                  ),
                                  MenuFlyoutItem(
                                    text: Text(revealerLabel()),
                                    onPressed: () {
                                      _handleToggleAutoRevealer(item);
                                    },
                                  ),
                                ],
                              ),
                            );
                          },
                        ),
                      );
                    },
                  ),
                ),
              ),
            ),
          );
        },
                ),
        ),
      ),
    );
  }

  /// 测试配置页：复用 ModifyPage 编辑，保存时导出到 data/test/VARIETY_TEST.ini
  Widget _buildTestPage(FluentThemeData theme) {
    final variety = _testVariety!;
    final gt = findGameTypeById(variety);
    final label = gt?.label ?? variety;

    return ScaffoldPage(
      header: PageHeader(
        leading: Padding(
          padding: const EdgeInsets.symmetric(horizontal: 12.0),
          child: IconButton(
            icon: const Icon(FluentIcons.back),
            onPressed: () async {
              if (await _confirmDiscardIfDirty(saveFn: _handleTestSave)) {
                if (!mounted) return;
                _stopDirtyTimer();
                setState(() {
                  _testVariety = null;
                  _searchKeyword = "";
                  _dirtyShown = false;
                  _searchController.clear();
                });
              }
            },
          ),
        ),
        title: Row(
          mainAxisSize: MainAxisSize.min,
          children: [
            Flexible(
              child: Text(
                'TEST · $label',
                overflow: TextOverflow.ellipsis,
                maxLines: 1,
                style: const TextStyle(fontWeight: FontWeight.w600),
              ),
            ),
            if (_dirtyShown) ...[
              const SizedBox(width: 8),
              Container(
                width: 8,
                height: 8,
                decoration: BoxDecoration(
                  color: Colors.orange,
                  shape: BoxShape.circle,
                ),
              ),
              const SizedBox(width: 4),
              Text(
                '未保存',
                style: TextStyle(
                  fontSize: 12,
                  color: Colors.orange,
                  fontWeight: FontWeight.w600,
                ),
              ),
            ],
            const SizedBox(width: 12),
            Flexible(
              child: _buildSearchBox(_searchSuggestionsFor(gt)),
            ),
          ],
        ),
        commandBar: CommandBar(
          mainAxisAlignment: MainAxisAlignment.end,
          primaryItems: [
            CommandBarButton(
              icon: const Icon(FluentIcons.refresh),
              label: const Text('RELOAD'),
              onPressed: _handleReload,
            ),
            const CommandBarSeparator(),
            CommandBarButton(
              icon: _isSaving
                  ? const SizedBox(
                      width: 16,
                      height: 16,
                      child: ProgressRing(strokeWidth: 2))
                  : const Icon(FluentIcons.save),
              label: const Text('SAVE'),
              onPressed: _isSaving ? null : _handleTestSave,
            ),
          ],
        ),
      ),
      content: CallbackShortcuts(
        bindings: {
          SingleActivator(LogicalKeyboardKey.keyS, control: true): () {
            if (!_isSaving) {
              _handleTestSave();
            }
          },
        },
        child: Focus(
          autofocus: true,
          child: Padding(
            padding: const EdgeInsets.symmetric(horizontal: 24.0),
            child: Column(
              children: [
                Expanded(
                  child: Card(
                    padding: EdgeInsets.zero,
                    borderRadius: BorderRadius.circular(8),
                    child: Center(
                      child: ConstrainedBox(
                        constraints: const BoxConstraints(maxWidth: 960),
                        child: ModifyPage(
                          key: _modifyKey,
                          projectPath: _testWorkDir,
                          gameType: variety,
                          searchKeyword: _searchKeyword,
                          isGlobalRelative: false,
                        ),
                      ),
                    ),
                  ),
                ),
            const SizedBox(height: 12),
            Container(
              padding: const EdgeInsets.symmetric(horizontal: 12.0, vertical: 8.0),
              child: Row(
                mainAxisAlignment: MainAxisAlignment.spaceBetween,
                children: [
                  Expanded(
                    child: Tooltip(
                      message: 'Exported on Save',
                      child: Row(
                        mainAxisSize: MainAxisSize.min,
                        children: [
                          Icon(
                            FluentIcons.test_beaker,
                            size: 14,
                            color: theme.typography.body?.color?.withValues(alpha: 0.6),
                          ),
                          const SizedBox(width: 8),
                          Flexible(
                            child: Text(
                              _testIniPath,
                              style: TextStyle(
                                fontSize: 12,
                                color: theme.accentColor,
                                decoration: TextDecoration.underline,
                              ),
                              overflow: TextOverflow.ellipsis,
                            ),
                          ),
                        ],
                      ),
                    ),
                  ),
                  const SizedBox(width: 20),
                  Text(
                    'Save exports to ${variety.toUpperCase()}_TEST.ini',
                    style: TextStyle(
                      fontSize: 12,
                      color: theme.typography.body?.color?.withValues(alpha: 0.6),
                    ),
                  ),
                ],
              ),
            ),
            const SizedBox(height: 12),
              ],
            ),
          ),
        ),
      ),
    );
  }

  Widget _buildBottomBar(Project project, FluentThemeData theme) {
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 12.0, vertical: 8.0),
      child: Row(
        mainAxisAlignment: MainAxisAlignment.spaceBetween,
        children: [
          Expanded(
            child: Tooltip(
              message: 'Click to Open With File Explorer',
              child: GestureDetector(
                onTap: () => _openFolder(project.path),
                child: Row(
                    mainAxisSize: MainAxisSize.min,
                    children: [
                      Icon(
                        FluentIcons.folder_open,
                        size: 14,
                        color: theme.typography.body?.color
                            ?.withValues(alpha: 0.6),
                      ),
                      const SizedBox(width: 8),
                      Flexible(
                        child: Text(
                          project.path,
                          style: TextStyle(
                            fontSize: 12,
                            color: theme.accentColor,
                            decoration: TextDecoration.underline,
                          ),
                          overflow: TextOverflow.ellipsis,
                        ),
                      ),
                    ],
                  ),
              ),
            ),
          ),
          const SizedBox(width: 20),
          Text(
            "Created at : ${project.createdAt}",
            style: TextStyle(
              fontSize: 12,
              color: theme.typography.body?.color?.withValues(alpha: 0.6),
            ),
          ),
        ],
      ),
    );
  }
}
