import 'package:fluent_ui/fluent_ui.dart';
import '../../shared/ini_reader.dart';
import '../section_widget.dart';
import '../setting_field.dart';

/// [io4] — 输入设置，字段集随游戏类型变化：
/// 基础:        test / service / coin
/// +sw1/sw2:    ekt / sekito
/// +mouse:      mu3
/// +mode:       idac / ekt / sekito / swdc / tokyo
/// +restrict:   idac / idz / swdc / tokyo
/// +foreground/volup/voldown: mercury
/// +mu3 按键:   mu3 (left1/left2/left3/leftSide/rightSide/right1/right2/right3/leftMenu/rightMenu)
class Io4Section extends StatefulWidget {
  final String projectPath;
  final String searchKeyword;
  final String gameType;
  const Io4Section({
    super.key,
    required this.projectPath,
    this.searchKeyword = '',
    this.gameType = '',
  });
  @override
  State<Io4Section> createState() => _Io4SectionState();
}

class _Io4SectionState extends State<Io4Section> implements ConfigSection {
  final _testCtrl = TextEditingController();
  final _serviceCtrl = TextEditingController();
  final _coinCtrl = TextEditingController();
  final _sw1Ctrl = TextEditingController();
  final _sw2Ctrl = TextEditingController();
  final _volUpCtrl = TextEditingController();
  final _volDownCtrl = TextEditingController();
  final Map<String, TextEditingController> _mu3Keys = {};
  bool _loading = true, _mouse = false, _foreground = false;
  String _mode = 'keyboard';
  int _restrict = 128;

  bool get _showMouse => widget.gameType == 'mu3';
  bool get _showMode =>
      ['idac', 'ekt', 'sekito', 'swdc', 'tokyo'].contains(widget.gameType);
  bool get _showSw => widget.gameType == 'ekt' || widget.gameType == 'sekito';
  bool get _showRestrict =>
      ['idac', 'idz', 'swdc', 'tokyo'].contains(widget.gameType);
  bool get _showMercury => widget.gameType == 'mercury';
  bool get _showMu3Keys => widget.gameType == 'mu3';

  static const _mu3KeyNames = [
    'left1',
    'left2',
    'left3',
    'leftSide',
    'rightSide',
    'right1',
    'right2',
    'right3',
    'leftMenu',
    'rightMenu',
  ];

  @override
  void initState() {
    super.initState();
    for (final k in _mu3KeyNames) {
      _mu3Keys[k] = TextEditingController();
    }
    _load();
  }

  @override
  void dispose() {
    for (final c in [
      _testCtrl,
      _serviceCtrl,
      _coinCtrl,
      _sw1Ctrl,
      _sw2Ctrl,
      _volUpCtrl,
      _volDownCtrl,
    ]) {
      c.dispose();
    }
    for (final c in _mu3Keys.values) {
      c.dispose();
    }
    super.dispose();
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    try {
      final s = (await IniReader.load(widget.projectPath))?.section('io4');
      if (s != null) {
        _testCtrl.text = s.getString('test');
        _serviceCtrl.text = s.getString('service');
        _coinCtrl.text = s.getString('coin');
        _sw1Ctrl.text = s.getString('sw1');
        _sw2Ctrl.text = s.getString('sw2');
        _volUpCtrl.text = s.getString('volup');
        _volDownCtrl.text = s.getString('voldown');
        _mouse = s.rawGetOrDefault('mouse') == '1';
        _foreground = s.getString('foreground') == '1';
        _mode = s.getString('mode', 'keyboard');
        _restrict = s.getInt('restrict', 128);
        for (final e in _mu3Keys.entries) {
          final v = s.rawGet(e.key);
          if (v != null && v.isNotEmpty) e.value.text = v;
        }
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
      'test': _testCtrl.text,
      'service': _serviceCtrl.text,
      'coin': _coinCtrl.text,
    };
    if (_showMouse) m['mouse'] = _mouse ? '1' : '0';
    if (_showMode) m['mode'] = _mode;
    if (_showSw) {
      m['sw1'] = _sw1Ctrl.text;
      m['sw2'] = _sw2Ctrl.text;
    }
    if (_showRestrict) m['restrict'] = _restrict.toString();
    if (_showMercury) {
      m['foreground'] = _foreground ? '1' : '0';
      m['volup'] = _volUpCtrl.text;
      m['voldown'] = _volDownCtrl.text;
    }
    if (_showMu3Keys) {
      m.addAll(_mu3Keys.map((k, v) => MapEntry(k, v.text)));
    }
    return {'io4': m};
  }

  @override
  Widget build(BuildContext context) {
    if (_loading) return const SizedBox.shrink();
    final kw = widget.searchKeyword;
    if (kw.isNotEmpty && !'io4'.contains(kw.toLowerCase())) {
      return const SizedBox.shrink();
    }

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        VkKeyRow(label: 'TEST', controller: _testCtrl),
        VkKeyRow(label: 'SERVICE', controller: _serviceCtrl),
        VkKeyRow(label: 'COIN', controller: _coinCtrl),
        if (_showMouse)
          SwitchField(
            projectPath: widget.projectPath,
            section: 'io4',
            field: 'mouse',
            label: 'Mouse Lever Emulation',
            value: _mouse,
            onChanged: (v) => setState(() => _mouse = v),
            searchKeyword: kw,
          ),
        if (_showMode)
          SettingField(
            projectPath: widget.projectPath,
            section: 'io4',
            field: 'mode',
            label: 'Input Mode',
            searchKeyword: kw,
            child: ComboBox<String>(
              value: _mode,
              items: [
                'keyboard',
                'xinput',
                'dinput',
              ].map((e) => ComboBoxItem(value: e, child: Text(e))).toList(),
              onChanged: (v) => setState(() => _mode = v!),
            ),
          ),
        if (_showSw) ...[
          VkKeyRow(label: 'SW1', controller: _sw1Ctrl),
          VkKeyRow(label: 'SW2', controller: _sw2Ctrl),
        ],
        if (_showRestrict)
          SettingField(
            projectPath: widget.projectPath,
            section: 'io4',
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
        if (_showMercury) ...[
          SwitchField(
            projectPath: widget.projectPath,
            section: 'io4',
            field: 'foreground',
            label: 'Foreground Window',
            value: _foreground,
            onChanged: (v) => setState(() => _foreground = v),
            searchKeyword: kw,
          ),
          VkKeyRow(label: 'VOL UP', controller: _volUpCtrl),
          VkKeyRow(label: 'VOL DOWN', controller: _volDownCtrl),
        ],
        if (_showMu3Keys) ...[
          const Padding(
            padding: EdgeInsets.only(top: 8),
            child: Text(
              'Key Bindings',
              style: TextStyle(fontWeight: FontWeight.w600),
            ),
          ),
          for (final name in _mu3KeyNames)
            VkKeyRow(label: name.toUpperCase(), controller: _mu3Keys[name]!),
        ],
      ],
    );
  }
}
