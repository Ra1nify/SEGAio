import 'package:fluent_ui/fluent_ui.dart';
import '../../shared/ini_reader.dart';
import '../section_widget.dart';
import '../setting_field.dart';

/// [button] — mai2 按钮绑定（p1Btn1–9 / p2Btn1–9, 9 = Select）
class ButtonSection extends StatefulWidget {
  final String projectPath;
  final String searchKeyword;
  const ButtonSection({
    super.key,
    required this.projectPath,
    this.searchKeyword = '',
  });
  @override
  State<ButtonSection> createState() => _ButtonSectionState();
}

class _ButtonSectionState extends State<ButtonSection>
    implements ConfigSection {
  bool _loading = true, _enable = true;
  final Map<String, TextEditingController> _btnCtrl = {};

  @override
  void initState() {
    super.initState();
    for (final p in ['p1', 'p2']) {
      for (int i = 1; i <= 9; i++) {
        _btnCtrl['${p}Btn$i'] = TextEditingController();
      }
    }
    _load();
  }

  @override
  void dispose() {
    for (final c in _btnCtrl.values) {
      c.dispose();
    }
    super.dispose();
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    try {
      final s = (await IniReader.load(widget.projectPath))?.section('button');
      if (s != null) {
        _enable = s.rawGetOrDefault('enable', '1') == '1';
        for (final e in _btnCtrl.entries) {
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
    final m = <String, String>{'enable': _enable ? '1' : '0'};
    m.addAll(_btnCtrl.map((k, v) => MapEntry(k, v.text)));
    return {'button': m};
  }

  @override
  Widget build(BuildContext context) {
    if (_loading) return const SizedBox.shrink();
    final kw = widget.searchKeyword;
    if (kw.isNotEmpty && !'button key'.contains(kw.toLowerCase())) {
      return const SizedBox.shrink();
    }

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        SwitchField(
          projectPath: widget.projectPath,
          section: 'button',
          field: 'enable',
          label: 'Enable Custom Buttons',
          value: _enable,
          onChanged: (v) => setState(() => _enable = v),
          searchKeyword: kw,
        ),
        for (final p in ['p1', 'p2'])
          Padding(
            padding: const EdgeInsets.only(top: 4),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(
                  p == 'p1' ? 'Player 1' : 'Player 2',
                  style: const TextStyle(fontWeight: FontWeight.w600),
                ),
                for (int i = 1; i <= 9; i++)
                  VkKeyRow(
                    label: 'Btn $i${i == 9 ? ' (Select)' : ''}',
                    controller: _btnCtrl['${p}Btn$i']!,
                  ),
              ],
            ),
          ),
      ],
    );
  }
}
