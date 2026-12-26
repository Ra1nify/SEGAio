import 'package:fluent_ui/fluent_ui.dart';
import '../../shared/ini_reader.dart';
import '../section_widget.dart';
import '../setting_field.dart';

/// [system] — ALLS 系统设置（freeplay / dipsw1-5）
class SystemSection extends StatefulWidget {
  final String projectPath;
  final String searchKeyword;
  const SystemSection({
    super.key,
    required this.projectPath,
    this.searchKeyword = '',
  });
  @override
  State<SystemSection> createState() => _SystemSectionState();
}

class _SystemSectionState extends State<SystemSection>
    implements ConfigSection {
  bool _loading = true, _enable = true, _freeplay = false;
  int _dipsw1 = 1, _dipsw2 = 1, _dipsw3 = 1, _dipsw4 = 0, _dipsw5 = 0;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    try {
      final s = (await IniReader.load(widget.projectPath))?.section('system');
      if (s != null) {
        _enable = s.rawGetOrDefault('enable', '1') == '1';
        _freeplay = s.getString('freeplay') == '1';
        _dipsw1 = s.getInt('dipsw1', 1);
        _dipsw2 = s.getInt('dipsw2', 1);
        _dipsw3 = s.getInt('dipsw3', 1);
        _dipsw4 = s.getInt('dipsw4');
        _dipsw5 = s.getInt('dipsw5');
      }
    } finally {
      if (mounted) setState(() => _loading = false);
    }
  }

  @override
  void reloadData() => _load();

  @override
  Map<String, Map<String, String>> getConfigData() => {
    'system': {
      'enable': _enable ? '1' : '0',
      'freeplay': _freeplay ? '1' : '0',
      'dipsw1': _dipsw1.toString(),
      'dipsw2': _dipsw2.toString(),
      'dipsw3': _dipsw3.toString(),
      'dipsw4': _dipsw4.toString(),
      'dipsw5': _dipsw5.toString(),
    },
  };

  @override
  Widget build(BuildContext context) {
    if (_loading) return const SizedBox.shrink();
    final kw = widget.searchKeyword;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        SwitchField(
          projectPath: widget.projectPath,
          section: 'system',
          field: 'enable',
          label: 'Enable System',
          value: _enable,
          onChanged: (v) => setState(() => _enable = v),
          searchKeyword: kw,
        ),
        if (_enable) ...[
          SwitchField(
            projectPath: widget.projectPath,
            section: 'system',
            field: 'freeplay',
            label: 'Free Play',
            value: _freeplay,
            onChanged: (v) => setState(() => _freeplay = v),
            searchKeyword: kw,
          ),
          SettingField(
            projectPath: widget.projectPath,
            section: 'system',
            field: 'dipsw1',
            label: 'LAN Install',
            searchKeyword: kw,
            child: ComboBox<int>(
              value: _dipsw1,
              items: const [
                ComboBoxItem(value: 1, child: Text('Server (1)')),
                ComboBoxItem(value: 0, child: Text('Client (0)')),
              ],
              onChanged: (v) => setState(() => _dipsw1 = v!),
            ),
          ),
          SettingField(
            projectPath: widget.projectPath,
            section: 'system',
            field: 'dipsw2',
            label: 'Monitor',
            searchKeyword: kw,
            child: ComboBox<int>(
              value: _dipsw2,
              items: const [
                ComboBoxItem(value: 0, child: Text('120 FPS')),
                ComboBoxItem(value: 1, child: Text('60 FPS')),
              ],
              onChanged: (v) => setState(() => _dipsw2 = v!),
            ),
          ),
          SettingField(
            projectPath: widget.projectPath,
            section: 'system',
            field: 'dipsw3',
            label: 'Cab Type',
            searchKeyword: kw,
            child: ComboBox<int>(
              value: _dipsw3,
              items: const [
                ComboBoxItem(value: 0, child: Text('SP')),
                ComboBoxItem(value: 1, child: Text('CVT')),
              ],
              onChanged: (v) => setState(() => _dipsw3 = v!),
            ),
          ),
        ],
      ],
    );
  }
}
