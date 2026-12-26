import 'dart:io';
import 'package:fluent_ui/fluent_ui.dart';
import 'package:file_picker/file_picker.dart';
import 'package:path/path.dart' as p;
import 'package:archive/archive.dart';
import 'package:intl/intl.dart';
import '../shared/app_paths.dart';
import '../config/registry.dart';
import '../shared/project.dart';
import '../services/app_settings.dart';
import '../services/segatools_updater.dart';
import 'dialogs.dart';

class ImportDialog {
  /// 单步 wizard「Create Config」：选路径（自动检测种类）+ 种类 + 命名 +
  /// Setup 开关，解压后直接建项目，不再跳转 ProjectDialogs 创建弹窗。
  static Future<void> show({
    required BuildContext context,
    required List<Project> currentProjects,
    required Function(Project) onSuccess,
  }) => _showCreate(
    context: context,
    currentProjects: currentProjects,
    onSuccess: onSuccess,
  );

  /// 「加载 segatools」入口：解压弹窗，额外有默认勾选的
  /// 「同时添加为项目」Checkbox；未勾选时仅解压并提示成功，不建项目；
  /// 勾选时仍走 ProjectDialogs.showCreateDialog 两段式（dialogs.dart 不动）。
  static Future<void> showLoad({
    required BuildContext context,
    required List<Project> currentProjects,
    required Function(Project) onSuccess,
  }) => _showLoad(
    context: context,
    currentProjects: currentProjects,
    onSuccess: onSuccess,
  );

  /// 扫描目录文件名，返回匹配 registry.detectFile 的游戏类型 ID 列表
  /// （仿 dialogs.dart 的检测逻辑）。
  static List<String> _detectTypes(String dirPath) {
    final dir = Directory(dirPath);
    if (!dir.existsSync()) return [];
    try {
      final files = dir.listSync().map((e) => p.basename(e.path)).toSet();
      final results = <String>[];
      for (final gt in gameTypes) {
        if (files.contains(gt.detectFile)) {
          results.add(gt.id);
        }
      }
      return results;
    } catch (_) {
      return [];
    }
  }

  static Future<void> _showCreate({
    required BuildContext context,
    required List<Project> currentProjects,
    required Function(Project) onSuccess,
  }) async {
    // segatoolsValid 沿用既有判断：settings.json 的 segatoolsVersion 非空
    final settings = await AppSettings.load();
    if (!context.mounted) return;
    bool segatoolsValid =
        settings.segatoolsVersion != null &&
        settings.segatoolsVersion!.isNotEmpty;

    final pathController = TextEditingController();
    final nameController = TextEditingController();
    String selectedType = sortedGameTypes.first.id;
    bool selectedSetup = true;
    String? warningText;
    bool isDownloadingSegatools = false;
    int segatoolsDownloadPct = 0;

    bool controllersDisposed = false;
    void disposeControllers() {
      if (controllersDisposed) return;
      controllersDisposed = true;
      pathController.dispose();
      nameController.dispose();
    }

    // 选路径后自动检测种类：唯一命中自动选中并清 warning；
    // 多命中提示数据冗余、零命中提示无法读取（均保持当前选择）。
    void applyDetection(String pathStr, StateSetter setDialogState) {
      if (pathStr.isEmpty) {
        setDialogState(() {
          warningText = null;
        });
        return;
      }
      final types = _detectTypes(pathStr);
      setDialogState(() {
        if (types.length == 1) {
          selectedType = types.first;
          warningText = null;
        } else if (types.length > 1) {
          warningText = '可能存在数据冗余';
        } else {
          warningText = '无法读取游戏类型';
        }
      });
    }

    await showDialog(
      context: context,
      builder: (dialogContext) => StatefulBuilder(
        builder: (dialogContext, setDialogState) {
          final bool canCreate =
              segatoolsValid &&
              nameController.text.isNotEmpty &&
              pathController.text.isNotEmpty;

          return ContentDialog(
            title: const Text('Create Config'),
            content: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                InfoLabel(
                  label: 'PATH',
                  child: Row(
                    children: [
                      Expanded(
                        child: TextBox(
                          controller: pathController,
                          placeholder: '选择游戏目录',
                          onChanged: (v) => applyDetection(v, setDialogState),
                        ),
                      ),
                      const SizedBox(width: 8),
                      Button(
                        child: const Icon(FluentIcons.folder_search),
                        onPressed: () async {
                          final dir = await FilePicker.getDirectoryPath(
                            lockParentWindow: true,
                          );
                          if (dir != null && dialogContext.mounted) {
                            pathController.text = dir;
                            applyDetection(dir, setDialogState);
                          }
                        },
                      ),
                    ],
                  ),
                ),
                if (warningText != null) ...[
                  const SizedBox(height: 8),
                  Row(
                    children: [
                      Icon(
                        FluentIcons.warning,
                        size: 14,
                        color: Colors.orange.normal,
                      ),
                      const SizedBox(width: 6),
                      Text(
                        warningText!,
                        style: TextStyle(
                          color: Colors.orange.normal,
                          fontSize: 12,
                        ),
                      ),
                    ],
                  ),
                ],
                const SizedBox(height: 16),
                InfoLabel(
                  label: 'VARIETY',
                  child: ComboBox<String>(
                    isExpanded: true,
                    value: selectedType,
                    items: sortedGameTypes
                        .map(
                          (gt) =>
                              ComboBoxItem(value: gt.id, child: Text(gt.label)),
                        )
                        .toList(),
                    onChanged: (v) {
                      if (v == null) return;
                      setDialogState(() {
                        selectedType = v;
                      });
                    },
                  ),
                ),
                const SizedBox(height: 16),
                InfoLabel(
                  label: 'NAME',
                  child: TextBox(
                    controller: nameController,
                    placeholder: 'e.g. init',
                    onChanged: (_) => setDialogState(() {}),
                  ),
                ),
                const SizedBox(height: 12),
                Checkbox(
                  checked: selectedSetup,
                  onChanged: (v) =>
                      setDialogState(() => selectedSetup = v ?? false),
                  content: const Text(
                    'Setup 模式（全量覆盖，含 segatools.ini；取消则只补缺失文件）',
                  ),
                ),
                if (!segatoolsValid) ...[
                  const SizedBox(height: 12),
                  Row(
                    children: [
                      Icon(
                        FluentIcons.warning,
                        size: 14,
                        color: Colors.orange.normal,
                      ),
                      const SizedBox(width: 6),
                      Text(
                        'segatools.zip 已损坏',
                        style: TextStyle(color: Colors.orange, fontSize: 12),
                      ),
                    ],
                  ),
                  const SizedBox(height: 8),
                  Align(
                    alignment: Alignment.centerLeft,
                    child: FilledButton(
                      onPressed: isDownloadingSegatools
                          ? null
                          : () async {
                              setDialogState(() {
                                isDownloadingSegatools = true;
                                segatoolsDownloadPct = 0;
                              });
                              try {
                                await SegatoolsUpdater.onlineUpdate((pct) {
                                  if (!dialogContext.mounted) return;
                                  setDialogState(() {
                                    segatoolsDownloadPct = pct;
                                  });
                                });
                                if (!dialogContext.mounted) return;
                                setDialogState(() {
                                  segatoolsValid = true;
                                  isDownloadingSegatools = false;
                                  segatoolsDownloadPct = 0;
                                });
                              } catch (e) {
                                if (!dialogContext.mounted) return;
                                setDialogState(() {
                                  isDownloadingSegatools = false;
                                });
                                displayInfoBar(
                                  dialogContext,
                                  builder: (c, close) => InfoBar(
                                    title: const Text('Download failed'),
                                    content: Text('$e'),
                                    severity: InfoBarSeverity.error,
                                  ),
                                );
                              }
                            },
                      child: Text(
                        isDownloadingSegatools
                            ? '下载 segatools $segatoolsDownloadPct%'
                            : '下载 segatools',
                      ),
                    ),
                  ),
                ],
              ],
            ),
            actions: [
              Button(
                child: const Text('取消'),
                onPressed: () => Navigator.pop(dialogContext),
              ),
              FilledButton(
                onPressed: canCreate
                    ? () async {
                        // 先取文本，后续 dispose 不影响已快照的值
                        final String nameText = nameController.text;
                        final String targetPath = pathController.text;
                        final String typeAtStart = selectedType;
                        final bool setupAtStart = selectedSetup;
                        try {
                          await extractVariety(
                            typeAtStart,
                            targetPath,
                            setup: setupAtStart,
                          );
                          final iniPath = p.join(targetPath, 'segatools.ini');
                          if (!await File(iniPath).exists()) {
                            final template =
                                await SegatoolsUpdater.getTemplateIni(
                                  typeAtStart,
                                );
                            if (template == null) {
                              throw Exception(
                                'Template not found in segatools.zip',
                              );
                            }
                            await File(iniPath).parent.create(recursive: true);
                            await File(iniPath).writeAsString(template);
                          }
                        } catch (e) {
                          if (!dialogContext.mounted) return;
                          displayInfoBar(
                            dialogContext,
                            builder: (c, close) => InfoBar(
                              title: const Text('Create failed'),
                              content: Text('$e'),
                              severity: InfoBarSeverity.error,
                            ),
                          );
                          return;
                        }
                        final project = Project(
                          id: DateTime.now().millisecondsSinceEpoch.toString(),
                          name: nameText,
                          path: targetPath,
                          type: typeAtStart,
                          createdAt: DateFormat(
                            'yyyy-MM-dd HH:mm',
                          ).format(DateTime.now()),
                          sortIndex: currentProjects.length,
                          errState: 0,
                        );
                        onSuccess(project);
                        if (!dialogContext.mounted) return;
                        Navigator.pop(dialogContext);
                        if (!context.mounted) return;
                        displayInfoBar(
                          context,
                          builder: (c, close) => const InfoBar(
                            title: Text('Import successful'),
                            content: Text('segatools has been installed.'),
                            severity: InfoBarSeverity.success,
                          ),
                        );
                      }
                    : null,
                child: const Text('创建'),
              ),
            ],
          );
        },
      ),
    );

    // 弹窗关闭后（取消 / 创建成功 / 遮罩关闭均经此）统一释放 controller
    disposeControllers();
  }

  static Future<void> _showLoad({
    required BuildContext context,
    required List<Project> currentProjects,
    required Function(Project) onSuccess,
  }) async {
    // 从 settings.json 读取 segatoolsVersion，有值即允许导入
    final settings = await AppSettings.load();
    final segatoolsVersion = settings.segatoolsVersion;
    if (!context.mounted) return;

    final pathController = TextEditingController();
    String selectedType = sortedGameTypes.first.id;
    bool selectedSetup = true;
    bool selectedAddProject = true;

    final bool segatoolsValid =
        segatoolsVersion != null && segatoolsVersion.isNotEmpty;

    showDialog(
      context: context,
      builder: (context) => StatefulBuilder(
        builder: (context, setDialogState) {
          final bool canImport =
              segatoolsValid && pathController.text.isNotEmpty;

          return ContentDialog(
            title: const Text('Import segatools'),
            content: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                InfoLabel(
                  label: 'VARIETY',
                  child: ComboBox<String>(
                    isExpanded: true,
                    value: selectedType,
                    items: sortedGameTypes
                        .map(
                          (gt) =>
                              ComboBoxItem(value: gt.id, child: Text(gt.label)),
                        )
                        .toList(),
                    onChanged: (v) {
                      if (v == null) return;
                      setDialogState(() {
                        selectedType = v;
                      });
                    },
                  ),
                ),
                const SizedBox(height: 16),
                InfoLabel(
                  label: 'PATH',
                  child: Row(
                    children: [
                      Expanded(
                        child: TextBox(
                          controller: pathController,
                          placeholder: '选择游戏目录',
                          onChanged: (_) => setDialogState(() {}),
                        ),
                      ),
                      const SizedBox(width: 8),
                      Button(
                        child: const Icon(FluentIcons.folder_search),
                        onPressed: () async {
                          final dir = await FilePicker.getDirectoryPath(
                            lockParentWindow: true,
                          );
                          if (dir != null) {
                            setDialogState(() {
                              pathController.text = dir;
                            });
                          }
                        },
                      ),
                    ],
                  ),
                ),
                const SizedBox(height: 12),
                Checkbox(
                  checked: selectedSetup,
                  onChanged: (v) =>
                      setDialogState(() => selectedSetup = v ?? false),
                  content: const Text('Setup 模式（全量覆盖，含 segatools.ini）'),
                ),
                Checkbox(
                  checked: selectedAddProject,
                  onChanged: (v) =>
                      setDialogState(() => selectedAddProject = v ?? false),
                  content: const Text('同时添加为项目'),
                ),
                if (!segatoolsValid) ...[
                  const SizedBox(height: 12),
                  Row(
                    children: [
                      Icon(
                        FluentIcons.warning,
                        size: 14,
                        color: Colors.orange.normal,
                      ),
                      const SizedBox(width: 6),
                      Text(
                        'segatools.zip 已损坏',
                        style: TextStyle(color: Colors.orange, fontSize: 12),
                      ),
                    ],
                  ),
                ],
              ],
            ),
            actions: [
              Button(
                child: const Text('Cancel'),
                onPressed: () => Navigator.pop(context),
              ),
              FilledButton(
                onPressed: canImport
                    ? () async {
                        try {
                          await extractVariety(
                            selectedType,
                            pathController.text,
                            setup: selectedSetup,
                          );
                          if (!context.mounted) return;
                          displayInfoBar(
                            context,
                            builder: (c, close) => const InfoBar(
                              title: Text('Import successful'),
                              content: Text('segatools has been installed.'),
                              severity: InfoBarSeverity.success,
                            ),
                          );
                        } catch (e) {
                          if (!context.mounted) return;
                          displayInfoBar(
                            context,
                            builder: (c, close) => InfoBar(
                              title: const Text('Import failed'),
                              content: Text('$e'),
                              severity: InfoBarSeverity.error,
                            ),
                          );
                          return;
                        }
                        if (!context.mounted) return;
                        final targetPath = pathController.text;
                        Navigator.pop(context);
                        if (!selectedAddProject) return;
                        ProjectDialogs.showCreateDialog(
                          context: context,
                          currentProjects: currentProjects,
                          onSuccess: onSuccess,
                          initialVariety: selectedType,
                          initialPath: targetPath,
                        );
                      }
                    : null,
                child: const Text('Import'),
              ),
            ],
          );
        },
      ),
    );
  }

  /// 从 segatools.zip 中解压指定 variety 目录到 targetPath（不嵌套）。
  ///
  /// [setup]=true 全量覆盖（默认）；false 时目标文件已存在则跳过，
  /// 包括 segatools.ini，不覆盖既有文件。
  static Future<void> extractVariety(
    String variety,
    String targetPath, {
    bool setup = true,
  }) async {
    final zipPath = p.join(AppPaths.dataDir, 'segatools.zip');
    debugPrint('[Import] segatools.zip: $zipPath');
    debugPrint(
      '[Import] target: $targetPath, variety: $variety, setup: $setup',
    );

    final outerBytes = await File(zipPath).readAsBytes();
    final outerArchive = ZipDecoder().decodeBytes(outerBytes);

    // 在外层 zip 中找到 $variety.zip 条目
    final innerEntry = outerArchive.firstWhere(
      (e) => e.name == '$variety.zip' && e.isFile,
    );

    // 内层 zip 解压到目标路径
    final innerBytes = innerEntry.content as List<int>;
    final innerArchive = ZipDecoder().decodeBytes(innerBytes);

    int count = 0;
    for (final entry in innerArchive) {
      if (!entry.isFile) continue;
      final outFile = File(p.join(targetPath, entry.name));
      if (!setup && await outFile.exists()) {
        debugPrint('[Import]   skipped (exists): ${entry.name}');
        continue;
      }
      await outFile.parent.create(recursive: true);
      await outFile.writeAsBytes(entry.content as List<int>);
      debugPrint('[Import]   extracted: ${entry.name}');
      count++;
    }
    debugPrint('[Import] done — $count files extracted');
  }
}
