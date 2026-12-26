import 'dart:io';

import 'package:fluent_ui/fluent_ui.dart';
import 'package:file_picker/file_picker.dart';
import 'package:path/path.dart' as p;
import '../../shared/ini_reader.dart';
import '../../shared/app_paths.dart';
import '../../services/chuniio_rs_updater.dart';
import '../section_widget.dart';
import '../setting_field.dart';

class ChuniioSection extends StatefulWidget {
  final String projectPath;
  final String searchKeyword;
  final bool isGlobalRelative;
  const ChuniioSection({
    super.key,
    required this.projectPath,
    this.searchKeyword = '',
    required this.isGlobalRelative,
  });
  @override
  State<ChuniioSection> createState() => _ChuniioSectionState();
}

class _ChuniioSectionState extends State<ChuniioSection>
    implements ConfigSection {
  final _pathCtrl = TextEditingController();
  final _path32Ctrl = TextEditingController();
  final _path64Ctrl = TextEditingController();
  bool _loading = true, _dual = false;

  bool _downloading = false;
  int _downloadPct = 0;
  String? _rsVersion;
  List<String> _deviceLabels = [];
  Map<String, List<String>> _deviceFiles = {};
  String? _selectedDevice;

  @override
  void initState() {
    super.initState();
    _load();
  }

  @override
  void dispose() {
    _pathCtrl.dispose();
    _path32Ctrl.dispose();
    _path64Ctrl.dispose();
    super.dispose();
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    try {
      final s = (await IniReader.load(widget.projectPath))?.section('chuniio');
      if (s != null) {
        _pathCtrl.text = s.getString('path');
        _path32Ctrl.text = s.getString('path32');
        _path64Ctrl.text = s.getString('path64');
        _dual = _path32Ctrl.text.isNotEmpty || _path64Ctrl.text.isNotEmpty;
      }
      await _scanRs();
    } finally {
      if (mounted) setState(() => _loading = false);
    }
  }

  /// 扫描已下载的 chuniio-rs（{dataDir}/chuniio-rs/{tag}/{chusan|chuni}/）。
  /// _x86/_x64 配对成一组，单文件模式每文件一组；两类都收集。
  Future<void> _scanRs() async {
    _rsVersion = await ChuniioRsUpdater.savedVersion();
    final files = <String, List<String>>{};
    if (_rsVersion != null) {
      final pairs = <String, Map<String, String>>{};
      void addSingle(String label, String path) {
        var key = label;
        if (files.containsKey(key) || pairs.containsKey(key)) {
          key = '$label(${p.basename(p.dirname(path))})';
        }
        files[key] = [path];
      }

      for (final flavor in ['chusan', 'chuni']) {
        final flavorDir = p.join(
          AppPaths.dataDir,
          'chuniio-rs',
          _rsVersion!,
          flavor,
        );
        for (final f in ChuniioRsUpdater.listDlls(flavorDir)) {
          final base = p
              .basename(f.path)
              .replaceAll(RegExp(r'\.dll$', caseSensitive: false), '');
          final lower = base.toLowerCase();
          String? arch;
          var device = base;
          if (lower.endsWith('_x86')) {
            arch = 'x86';
            device = base.substring(0, base.length - 4);
          } else if (lower.endsWith('_x64')) {
            arch = 'x64';
            device = base.substring(0, base.length - 4);
          }
          if (device.toLowerCase().startsWith('chuniio_')) {
            device = device.substring('chuniio_'.length);
          }
          if (arch != null) {
            (pairs[device] ??= {})[arch] = f.path;
          } else {
            addSingle(device, f.path);
          }
        }
      }
      for (final entry in pairs.entries) {
        final m = entry.value;
        var key = entry.key;
        if (files.containsKey(key)) key = '$key(pair)';
        files[key] = [
          if (m['x86'] != null) m['x86']!,
          if (m['x64'] != null) m['x64']!,
        ];
      }
    }
    _deviceFiles = files;
    _deviceLabels = files.keys.toList()..sort();
    if (_selectedDevice != null && !_deviceFiles.containsKey(_selectedDevice)) {
      _selectedDevice = null;
    }
  }

  @override
  void reloadData() => _load();

  Future<void> _pickDll(TextEditingController c) async {
    final r = await FilePicker.pickFiles(
      allowedExtensions: ['dll'],
      type: FileType.custom,
    );
    if (r != null) {
      setState(
        () => c.text = widget.isGlobalRelative
            ? p.relative(r.files.single.path!, from: widget.projectPath)
            : p.normalize(r.files.single.path!),
      );
    }
  }

  String _toStoredPath(String path) => widget.isGlobalRelative
      ? p.relative(path, from: widget.projectPath)
      : p.normalize(path);

  /// 口味判定（定死）：_dual 或项目目录存在 chusanApp.exe → chusan，否则 chuni。
  bool get _downloadIsChusan =>
      _dual || File(p.join(widget.projectPath, 'chusanApp.exe')).existsSync();

  void _applyDevice(String label) {
    final files = _deviceFiles[label];
    if (files == null || files.isEmpty) return;
    setState(() {
      _selectedDevice = label;
      if (files.length == 2) {
        final x86 = files.firstWhere(
          (f) => f.toLowerCase().endsWith('_x86.dll'),
          orElse: () => files[0],
        );
        final x64 = files.firstWhere(
          (f) => f.toLowerCase().endsWith('_x64.dll'),
          orElse: () => files[1],
        );
        _dual = true;
        _path32Ctrl.text = _toStoredPath(x86);
        _path64Ctrl.text = _toStoredPath(x64);
      } else {
        _dual = false;
        _pathCtrl.text = _toStoredPath(files.single);
      }
    });
  }

  Future<void> _downloadLatest() async {
    if (_downloading) return;
    setState(() {
      _downloading = true;
      _downloadPct = 0;
    });
    try {
      final isChusan = _downloadIsChusan;
      final asset = await ChuniioRsUpdater.fetchLatest(isChusan: isChusan);
      if (asset == null) {
        throw Exception('未找到 chuniio-rs ${isChusan ? 'chusan' : 'chuni'} 资产');
      }
      await ChuniioRsUpdater.downloadAndExtract(
        asset,
        isChusan: isChusan,
        onProgress: (pct) {
          if (mounted) setState(() => _downloadPct = pct);
        },
      );
      await _scanRs();
      if (mounted) {
        displayInfoBar(
          context,
          builder: (c, close) => InfoBar(
            title: const Text('chuniio-rs'),
            content: Text('下载完成 ${_rsVersion ?? asset.tag}'),
            severity: InfoBarSeverity.success,
          ),
        );
      }
    } catch (e) {
      if (mounted) {
        displayInfoBar(
          context,
          builder: (c, close) => InfoBar(
            title: const Text('下载失败'),
            content: Text(e.toString()),
            severity: InfoBarSeverity.error,
          ),
        );
      }
    } finally {
      if (mounted) setState(() => _downloading = false);
    }
  }

  @override
  Map<String, Map<String, String>> getConfigData() {
    final m = <String, String>{};
    if (_dual) {
      m['path32'] = _path32Ctrl.text;
      m['path64'] = _path64Ctrl.text;
    } else {
      m['path'] = _pathCtrl.text;
    }
    return {'chuniio': m};
  }

  @override
  Widget build(BuildContext context) {
    if (_loading) return const SizedBox.shrink();
    final kw = widget.searchKeyword;
    final versionText = _rsVersion == null
        ? '未下载'
        : _rsVersion!.startsWith('v')
        ? '当前 $_rsVersion'
        : '当前 v$_rsVersion';
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        SettingField(
          projectPath: widget.projectPath,
          section: 'chuniio',
          field: 'path',
          label: 'Single DLL Mode',
          searchKeyword: kw,
          child: ToggleSwitch(
            checked: !_dual,
            onChanged: (v) => setState(() => _dual = !v),
            content: Text(_dual ? 'Dual DLL' : 'Single DLL'),
          ),
        ),
        if (!_dual)
          SettingField(
            projectPath: widget.projectPath,
            section: 'chuniio',
            field: 'path',
            label: 'chuniio DLL Path',
            searchKeyword: kw,
            child: Row(
              children: [
                Expanded(
                  child: TextBox(
                    controller: _pathCtrl,
                    placeholder: 'chuniio.dll',
                  ),
                ),
                const SizedBox(width: 8),
                Button(
                  child: const Icon(FluentIcons.file_system),
                  onPressed: () => _pickDll(_pathCtrl),
                ),
              ],
            ),
          )
        else ...[
          SettingField(
            projectPath: widget.projectPath,
            section: 'chuniio',
            field: 'path32',
            label: 'x86 DLL Path',
            searchKeyword: kw,
            child: Row(
              children: [
                Expanded(
                  child: TextBox(
                    controller: _path32Ctrl,
                    placeholder: 'chuniio_x86.dll',
                  ),
                ),
                const SizedBox(width: 8),
                Button(
                  child: const Icon(FluentIcons.file_system),
                  onPressed: () => _pickDll(_path32Ctrl),
                ),
              ],
            ),
          ),
          SettingField(
            projectPath: widget.projectPath,
            section: 'chuniio',
            field: 'path64',
            label: 'x64 DLL Path',
            searchKeyword: kw,
            child: Row(
              children: [
                Expanded(
                  child: TextBox(
                    controller: _path64Ctrl,
                    placeholder: 'chuniio_x64.dll',
                  ),
                ),
                const SizedBox(width: 8),
                Button(
                  child: const Icon(FluentIcons.file_system),
                  onPressed: () => _pickDll(_path64Ctrl),
                ),
              ],
            ),
          ),
        ],
        SettingField(
          projectPath: widget.projectPath,
          section: 'chuniio',
          field: 'path',
          label: 'chuniio-rs',
          searchKeyword: kw,
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Row(
                children: [
                  Button(
                    onPressed: _downloading ? null : _downloadLatest,
                    child: _downloading
                        ? Row(
                            mainAxisSize: MainAxisSize.min,
                            children: [
                              const SizedBox(
                                width: 14,
                                height: 14,
                                child: ProgressRing(strokeWidth: 2),
                              ),
                              const SizedBox(width: 8),
                              Text('$_downloadPct%'),
                            ],
                          )
                        : const Text('下载最新'),
                  ),
                  const SizedBox(width: 8),
                  Text(versionText),
                ],
              ),
              if (_deviceLabels.isNotEmpty) ...[
                const SizedBox(height: 8),
                ComboBox<String>(
                  isExpanded: true,
                  value: _deviceLabels.contains(_selectedDevice)
                      ? _selectedDevice
                      : null,
                  placeholder: const Text('选择设备'),
                  items: _deviceLabels
                      .map((l) => ComboBoxItem(value: l, child: Text(l)))
                      .toList(),
                  onChanged: (v) {
                    if (v != null) _applyDevice(v);
                  },
                ),
              ],
            ],
          ),
        ),
      ],
    );
  }
}
