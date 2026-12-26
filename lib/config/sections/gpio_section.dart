import 'package:fluent_ui/fluent_ui.dart';
import '../../shared/ini_reader.dart';
import '../section_widget.dart';
import '../setting_field.dart';

/// [gpio] — 拨码开关(及部分机型上的 test/service 按键)
class GpioSection extends StatefulWidget {
  final String projectPath;
  final String searchKeyword;
  final String gameType; // kemono 额外有 test/service 键
  const GpioSection({
    super.key,
    required this.projectPath,
    this.searchKeyword = '',
    this.gameType = '',
  });
  @override
  State<GpioSection> createState() => _GpioSectionState();
}

class _GpioSectionState extends State<GpioSection> implements ConfigSection {
  bool _loading = true, _dipsw1 = true;
  final _testCtrl = TextEditingController();
  final _serviceCtrl = TextEditingController();

  bool get _showKeys => widget.gameType == 'kemono';

  @override
  void initState() {
    super.initState();
    _load();
  }

  @override
  void dispose() {
    _testCtrl.dispose();
    _serviceCtrl.dispose();
    super.dispose();
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    try {
      final s = (await IniReader.load(widget.projectPath))?.section('gpio');
      if (s != null) {
        _dipsw1 = s.rawGetOrDefault('dipsw1', '1') == '1';
        _testCtrl.text = s.getString('test');
        _serviceCtrl.text = s.getString('service');
      }
    } finally {
      if (mounted) setState(() => _loading = false);
    }
  }

  @override
  void reloadData() => _load();

  @override
  Map<String, Map<String, String>> getConfigData() {
    final m = <String, String>{'dipsw1': _dipsw1 ? '1' : '0'};
    if (_showKeys) {
      m['test'] = _testCtrl.text;
      m['service'] = _serviceCtrl.text;
    }
    return {'gpio': m};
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
          section: 'gpio',
          field: 'dipsw1',
          label: 'DIP Switch 1',
          value: _dipsw1,
          onChanged: (v) => setState(() => _dipsw1 = v),
          searchKeyword: kw,
        ),
        if (_showKeys) ...[
          VkKeyRow(label: 'TEST', controller: _testCtrl),
          VkKeyRow(label: 'SERVICE', controller: _serviceCtrl),
        ],
      ],
    );
  }
}
