import 'package:fluent_ui/fluent_ui.dart';
import '../../shared/ini_reader.dart';
import '../section_widget.dart';
import '../setting_field.dart';

/// [printer] — 打印机模拟(cm / ekt / fgo / kemono / sekito)
class PrinterSection extends StatefulWidget {
  final String projectPath;
  final String searchKeyword;
  final String gameType; // fgo/sekito 有 rotate180, kemono 有 waitTime
  const PrinterSection({
    super.key,
    required this.projectPath,
    this.searchKeyword = '',
    this.gameType = '',
  });
  @override
  State<PrinterSection> createState() => _PrinterSectionState();
}

class _PrinterSectionState extends State<PrinterSection>
    implements ConfigSection {
  bool _loading = true, _enable = true, _rotate180 = false;
  final _serialNoCtrl = TextEditingController(text: '"5A-A123"');
  final _outPathCtrl = TextEditingController(text: 'DEVICE\\print');
  int _waitTime = 20000;

  bool get _showWaitTime => widget.gameType == 'kemono';
  bool get _showRotate =>
      widget.gameType == 'fgo' || widget.gameType == 'sekito';

  @override
  void initState() {
    super.initState();
    _load();
  }

  @override
  void dispose() {
    _serialNoCtrl.dispose();
    _outPathCtrl.dispose();
    super.dispose();
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    try {
      final s = (await IniReader.load(widget.projectPath))?.section('printer');
      if (s != null) {
        _enable = s.rawGetOrDefault('enable', '1') == '1';
        _serialNoCtrl.text = s.rawGetOrDefault('serial_no', '"5A-A123"');
        _outPathCtrl.text = s.rawGetOrDefault(
          'printerOutPath',
          'DEVICE\\print',
        );
        _rotate180 = s.getString('rotate180') == '1';
        _waitTime = s.getInt('waitTime', 20000);
      }
    } finally {
      if (mounted) setState(() => _loading = false);
    }
  }

  @override
  void reloadData() => _load();

  @override
  Map<String, Map<String, String>> getConfigData() {
    final m = <String, String>{
      'enable': _enable ? '1' : '0',
      'serial_no': _serialNoCtrl.text,
      'printerOutPath': _outPathCtrl.text,
    };
    if (_showWaitTime) m['waitTime'] = _waitTime.toString();
    if (_showRotate) m['rotate180'] = _rotate180 ? '1' : '0';
    return {'printer': m};
  }

  @override
  Widget build(BuildContext context) {
    if (_loading) return const SizedBox.shrink();
    final kw = widget.searchKeyword;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        SwitchField(
          projectPath: widget.projectPath,
          section: 'printer',
          field: 'enable',
          label: 'Enable Printer Emulation',
          value: _enable,
          onChanged: (v) => setState(() => _enable = v),
          searchKeyword: kw,
        ),
        SettingField(
          projectPath: widget.projectPath,
          section: 'printer',
          field: 'serial_no',
          label: 'Serial Number',
          searchKeyword: kw,
          child: TextBox(controller: _serialNoCtrl),
        ),
        SettingField(
          projectPath: widget.projectPath,
          section: 'printer',
          field: 'printerOutPath',
          label: 'Output Path',
          searchKeyword: kw,
          child: TextBox(
            controller: _outPathCtrl,
            placeholder: 'DEVICE\\print',
          ),
        ),
        if (_showWaitTime)
          SettingField(
            projectPath: widget.projectPath,
            section: 'printer',
            field: 'waitTime',
            label: 'Wait Time (ms)',
            searchKeyword: kw,
            child: SizedBox(
              width: 160,
              child: NumberBox<int>(
                value: _waitTime,
                onChanged: (v) {
                  if (v != null) setState(() => _waitTime = v);
                },
                min: 0,
                max: 600000,
                mode: SpinButtonPlacementMode.inline,
              ),
            ),
          ),
        if (_showRotate)
          SwitchField(
            projectPath: widget.projectPath,
            section: 'printer',
            field: 'rotate180',
            label: 'Rotate 180°',
            value: _rotate180,
            onChanged: (v) => setState(() => _rotate180 = v),
            searchKeyword: kw,
          ),
      ],
    );
  }
}
