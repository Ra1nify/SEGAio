import 'package:fluent_ui/fluent_ui.dart';
import '../../shared/ini_reader.dart';
import '../section_widget.dart';

/// [led] — LED 输出方式（chusan/chuni/mu3 的 cab/controller 输出选项）。
/// cxb 的 [led] 只有 enable（板卡开关形式），此处兼容显示。
class LedOutputSection extends StatefulWidget {
  final String projectPath;
  final String searchKeyword;
  const LedOutputSection({
    super.key,
    required this.projectPath,
    this.searchKeyword = '',
  });
  @override
  State<LedOutputSection> createState() => _LedOutputSectionState();
}

class _LedOutputSectionState extends State<LedOutputSection>
    implements ConfigSection {
  bool _loading = true;
  bool _boardEnable = false, _boardHasEnable = false;
  bool _cabPipe = false,
      _cabSerial = false,
      _ctrlPipe = false,
      _ctrlSerial = false,
      _openithm = false;
  final _portCtrl = TextEditingController();
  final _baudCtrl = TextEditingController();

  @override
  void initState() {
    super.initState();
    _load();
  }

  @override
  void dispose() {
    _portCtrl.dispose();
    _baudCtrl.dispose();
    super.dispose();
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    try {
      final s = (await IniReader.load(widget.projectPath))?.section('led');
      if (s != null) {
        _boardHasEnable =
            s.values.containsKey('enable') || s.commented.containsKey('enable');
        _boardEnable = s.rawGetOrDefault('enable') == '1';
        _cabPipe = s.rawGetOrDefault('cabLedOutputPipe') == '1';
        _cabSerial = s.rawGetOrDefault('cabLedOutputSerial') == '1';
        _ctrlPipe = s.rawGetOrDefault('controllerLedOutputPipe') == '1';
        _ctrlSerial = s.rawGetOrDefault('controllerLedOutputSerial') == '1';
        _openithm = s.rawGetOrDefault('controllerLedOutputOpeNITHM') == '1';
        _portCtrl.text = s.rawGetOrDefault('serialPort', 'COM5');
        _baudCtrl.text = s.rawGetOrDefault('serialBaud', '921600');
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
      'cabLedOutputPipe': _cabPipe ? '1' : '0',
      'cabLedOutputSerial': _cabSerial ? '1' : '0',
      'controllerLedOutputPipe': _ctrlPipe ? '1' : '0',
      'controllerLedOutputSerial': _ctrlSerial ? '1' : '0',
      'controllerLedOutputOpeNITHM': _openithm ? '1' : '0',
      'serialPort': _portCtrl.text.isEmpty ? 'COM5' : _portCtrl.text,
      'serialBaud': _baudCtrl.text.isEmpty ? '921600' : _baudCtrl.text,
    };
    if (_boardHasEnable) {
      m['enable'] = _boardEnable ? '1' : '0'; // cxb: [led] enable=1
    }
    return {'led': m};
  }

  Widget _sw(String label, bool val, ValueChanged<bool> onChanged) {
    if (widget.searchKeyword.isNotEmpty &&
        !label.toLowerCase().contains(widget.searchKeyword.toLowerCase())) {
      return const SizedBox.shrink();
    }
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 6),
      child: ToggleSwitch(
        checked: val,
        onChanged: onChanged,
        content: Text(label),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    if (_loading) return const SizedBox.shrink();
    final kw = widget.searchKeyword;
    const targets = [
      'Billboard',
      'Controller',
      'Pipe',
      'Serial',
      'OpeNITHM',
      'COM',
      'Baud',
    ];
    if (kw.isNotEmpty &&
        !targets.any((l) => l.toLowerCase().contains(kw.toLowerCase()))) {
      return const SizedBox.shrink();
    }

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        if (_boardHasEnable)
          _sw(
            'LED Board Emulation',
            _boardEnable,
            (v) => setState(() => _boardEnable = v),
          ),
        if (kw.isEmpty ||
            'billboard'.contains(kw.toLowerCase()) ||
            'pipe'.contains(kw.toLowerCase()) ||
            'serial'.contains(kw.toLowerCase()))
          InfoLabel(
            label: 'Billboard LED',
            child: Row(
              children: [
                _sw(
                  'Pipe Output',
                  _cabPipe,
                  (v) => setState(() => _cabPipe = v),
                ),
                const SizedBox(width: 20),
                _sw(
                  'Serial Output',
                  _cabSerial,
                  (v) => setState(() => _cabSerial = v),
                ),
              ],
            ),
          ),
        const SizedBox(height: 8),
        if (kw.isEmpty ||
            'controller'.contains(kw.toLowerCase()) ||
            'openithm'.contains(kw.toLowerCase()))
          InfoLabel(
            label: 'Controller LED',
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Row(
                  children: [
                    _sw(
                      'Pipe Output',
                      _ctrlPipe,
                      (v) => setState(() => _ctrlPipe = v),
                    ),
                    const SizedBox(width: 20),
                    _sw(
                      'Serial Output',
                      _ctrlSerial,
                      (v) => setState(() => _ctrlSerial = v),
                    ),
                  ],
                ),
                _sw(
                  'Use OpeNITHM Protocol',
                  _openithm,
                  (v) => setState(() => _openithm = v),
                ),
              ],
            ),
          ),
        if (kw.isEmpty ||
            'com'.contains(kw.toLowerCase()) ||
            'baud'.contains(kw.toLowerCase()))
          Row(
            children: [
              Expanded(
                child: InfoLabel(
                  label: 'Serial Port',
                  child: TextBox(controller: _portCtrl, placeholder: 'COM5'),
                ),
              ),
              const SizedBox(width: 20),
              Expanded(
                child: InfoLabel(
                  label: 'Baud Rate',
                  child: TextBox(controller: _baudCtrl, placeholder: '921600'),
                ),
              ),
            ],
          ),
      ],
    );
  }
}
