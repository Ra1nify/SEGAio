import 'package:fluent_ui/fluent_ui.dart';
import '../../shared/ini_reader.dart';
import '../section_widget.dart';

/// [keyboard] — 键盘绑定，键集随游戏类型变化。
/// 加载时会额外发现 ini 中已存在但不在预设内的键，一并展示。
class KeyboardSection extends StatefulWidget {
  final String projectPath;
  final String searchKeyword;
  final String gameType;
  const KeyboardSection({
    super.key,
    required this.projectPath,
    this.searchKeyword = '',
    this.gameType = '',
  });
  @override
  State<KeyboardSection> createState() => _KeyboardSectionState();
}

class _KeyboardSectionState extends State<KeyboardSection>
    implements ConfigSection {
  bool _loading = true;
  final Map<String, TextEditingController> _keys = {};

  /// 预设键集（key → 显示名）。speed_modifier 是数字而非 VK 码。
  static const Map<String, Map<String, String>> _presets = {
    // ekt/sekito terminal 及通用导航键
    'terminal': {
      'cancel': 'Cancel',
      'decide': 'Decide',
      'up': 'Up',
      'down': 'Down',
      'left': 'Left',
      'right': 'Right',
      'reserve': 'Reserve',
      'left_2': 'Left 2',
      'right_2': 'Right 2',
    },
    // ekt/sekito satellite
    'satellite': {
      'menu': 'Menu',
      'start': 'Start',
      'stratagem': 'Stratagem',
      'stratagem_lock': 'Stratagem Lock',
      'hougu': 'Hougu', 'ryuuha': 'Ryuuha',
      'tenkey_0': 'Tenkey 0',
      'tenkey_1': 'Tenkey 1',
      'tenkey_2': 'Tenkey 2',
      'tenkey_3': 'Tenkey 3',
      'tenkey_4': 'Tenkey 4',
      'tenkey_5': 'Tenkey 5',
      'tenkey_6': 'Tenkey 6',
      'tenkey_7': 'Tenkey 7',
      'tenkey_8': 'Tenkey 8',
      'tenkey_9': 'Tenkey 9',
      'tenkey_clear': 'Tenkey Clear',
      'tenkey_enter': 'Tenkey Enter',
      'vol_up': 'Volume Up', 'vol_down': 'Volume Down',
      'trackball_up': 'Trackball Up', 'trackball_right': 'Trackball Right',
      'trackball_down': 'Trackball Down', 'trackball_left': 'Trackball Left',
      'speed_modifier': 'Speed Modifier', // 数字
    },
    // apm3
    'apm3': {
      'start': 'Start',
      'home': 'Home',
      'up': 'Up',
      'right': 'Right',
      'down': 'Down',
      'left': 'Left',
      'button1': 'Button 1',
      'button2': 'Button 2',
      'button3': 'Button 3',
      'button4': 'Button 4',
      'button5': 'Button 5',
      'button6': 'Button 6',
      'button7': 'Button 7',
      'button8': 'Button 8',
    },
    // fgo
    'fgo': {
      'up': 'Up',
      'down': 'Down',
      'left': 'Left',
      'right': 'Right',
      'dash': 'Dash',
      'target': 'Target',
      'attack': 'Attack',
      'np': 'NP',
      'camera': 'Camera',
    },
    // tokyo
    'tokyo': {
      'leftBlue': 'Left Blue',
      'centerYellow': 'Center Yellow',
      'rightRed': 'Right Red',
      'footLeft': 'Foot Left',
      'footRight': 'Foot Right',
      'jump1': 'Jump 1',
      'jump2': 'Jump 2',
      'jump3': 'Jump 3',
      'jump4': 'Jump 4',
      'jump5': 'Jump 5',
      'jump6': 'Jump 6',
      'jumpAll': 'Jump All',
    },
  };

  Map<String, String> get _preset =>
      _presets[widget.gameType] ??
      (widget.gameType == 'ekt' || widget.gameType == 'sekito'
          ? _presets['terminal']!
          : const {});

  static const _numericKeys = {'speed_modifier'};

  @override
  void initState() {
    super.initState();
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
      // 先释放旧的 controller
      for (final c in _keys.values) {
        c.dispose();
      }
      _keys.clear();
      for (final k in _preset.keys) {
        _keys[k] = TextEditingController();
      }

      final s = (await IniReader.load(widget.projectPath))?.section('keyboard');
      final extra = <String>{};
      if (s != null) {
        // 发现 ini 中存在但不在预设内的键
        for (final k in s.values.keys) {
          if (!_keys.containsKey(k)) extra.add(k);
        }
        for (final k in extra) {
          _keys[k] = TextEditingController();
        }
        for (final e in _keys.entries) {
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
  Map<String, Map<String, String>> getConfigData() => {
    'keyboard': _keys.map((k, v) => MapEntry(k, v.text)),
  };

  @override
  Widget build(BuildContext context) {
    if (_loading) return const SizedBox.shrink();
    final kw = widget.searchKeyword;

    final rows = _keys.entries
        .where(
          (e) =>
              kw.isEmpty ||
              e.key.toLowerCase().contains(kw.toLowerCase()) ||
              (_preset[e.key] ?? '').toLowerCase().contains(kw.toLowerCase()),
        )
        .toList();

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        for (final e in rows)
          _numericKeys.contains(e.key)
              ? Padding(
                  padding: const EdgeInsets.symmetric(vertical: 4),
                  child: Row(
                    children: [
                      Expanded(flex: 3, child: Text(_preset[e.key] ?? e.key)),
                      Expanded(
                        flex: 7,
                        child: SizedBox(
                          width: 160,
                          child: TextBox(
                            controller: e.value,
                            placeholder: 'e.g. 10',
                          ),
                        ),
                      ),
                    ],
                  ),
                )
              : VkKeyRow(label: _preset[e.key] ?? e.key, controller: e.value),
      ],
    );
  }
}
