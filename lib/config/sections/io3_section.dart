import 'package:fluent_ui/fluent_ui.dart';
import '../../shared/ini_reader.dart';
import '../section_widget.dart';
import '../setting_field.dart';

/// [io3] — 输入设置，字段集随游戏类型变化：
/// chusan/chuni: test / service / coin / ir
/// carol:        test / service / coin
/// kemono:       test / service / coin + left/right/up/down/red/green/blue/start
/// idz:          test / service / coin + mode + restrict
/// diva:         test / service / coin + mode(mouse)
class Io3Section extends StatefulWidget {
  final String projectPath;
  final String searchKeyword;
  final String gameType;
  const Io3Section({
    super.key,
    required this.projectPath,
    this.searchKeyword = '',
    this.gameType = '',
  });
  @override
  State<Io3Section> createState() => _Io3SectionState();
}

class _Io3SectionState extends State<Io3Section> implements ConfigSection {
  bool _loading = true;
  String _mode = 'keyboard';
  int _restrict = 128;
  final Map<String, TextEditingController> _keys = {};

  /// 各游戏类型的键位列表（idz/diva 的 mode 与 restrict 单独处理）
  static const Map<String, List<String>> _keySets = {
    'chusan': ['test', 'service', 'coin', 'ir'],
    'chuni': ['test', 'service', 'coin', 'ir'],
    'carol': ['test', 'service', 'coin'],
    'kemono': [
      'test',
      'service',
      'coin',
      'left',
      'right',
      'up',
      'down',
      'red',
      'green',
      'blue',
      'start',
    ],
  };

  bool get _showMode => widget.gameType == 'idz' || widget.gameType == 'diva';
  bool get _showRestrict => widget.gameType == 'idz';

  @override
  void initState() {
    super.initState();
    for (final k
        in _keySets[widget.gameType] ?? const ['test', 'service', 'coin']) {
      _keys[k] = TextEditingController();
    }
    _load();
  }

  @override
  void dispose() {
    for (final c in _keys.values) {
      c.dispose();
    }
    super.dispose();
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    try {
      final s = (await IniReader.load(widget.projectPath))?.section('io3');
      if (s != null) {
        for (final e in _keys.entries) {
          final v = s.rawGet(e.key);
          if (v != null && v.isNotEmpty) e.value.text = v;
        }
        _mode = s.getString('mode', 'keyboard');
        _restrict = s.getInt('restrict', 128);
      }
    } finally {
      if (mounted) setState(() => _loading = false);
    }
  }

  @override
  void reloadData() => _load();

  @override
  Map<String, Map<String, String>> getConfigData() {
    final m = <String, String>{};
    for (final e in _keys.entries) {
      if (e.value.text.isNotEmpty) m[e.key] = e.value.text;
    }
    if (_showMode) m['mode'] = _mode;
    if (_showRestrict) m['restrict'] = _restrict.toString();
    return {'io3': m};
  }

  @override
  Widget build(BuildContext context) {
    if (_loading) return const SizedBox.shrink();
    final kw = widget.searchKeyword;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        ..._keys.entries.map(
          (e) => VkKeyRow(label: e.key.toUpperCase(), controller: e.value),
        ),
        if (_showMode)
          SettingField(
            projectPath: widget.projectPath,
            section: 'io3',
            field: 'mode',
            label: 'Input Mode',
            searchKeyword: kw,
            child: ComboBox<String>(
              value: _mode,
              items:
                  (widget.gameType == 'diva'
                          ? ['keyboard', 'mouse']
                          : ['keyboard', 'xinput', 'dinput'])
                      .map((e) => ComboBoxItem(value: e, child: Text(e)))
                      .toList(),
              onChanged: (v) => setState(() => _mode = v!),
            ),
          ),
        if (_showRestrict)
          SettingField(
            projectPath: widget.projectPath,
            section: 'io3',
            field: 'restrict',
            label: 'Steering Restrict (max 128)',
            searchKeyword: kw,
            child: SizedBox(
              width: 160,
              child: NumberBox<int>(
                value: _restrict,
                onChanged: (v) {
                  if (v != null) setState(() => _restrict = v);
                },
                min: 0,
                max: 128,
                mode: SpinButtonPlacementMode.inline,
              ),
            ),
          ),
      ],
    );
  }
}
