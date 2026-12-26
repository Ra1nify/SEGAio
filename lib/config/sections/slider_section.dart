import 'package:fluent_ui/fluent_ui.dart';
import '../../shared/ini_reader.dart';
import '../../shared/vk.dart';
import '../section_widget.dart';

/// [slider] — 滑条触控模拟（chusan/chuni 32 格；diva 仅 cell1-8）
class SliderSection extends StatefulWidget {
  final String projectPath;
  final String searchKeyword;
  final String gameType;
  const SliderSection({
    super.key,
    required this.projectPath,
    this.searchKeyword = '',
    this.gameType = '',
  });
  @override
  State<SliderSection> createState() => _SliderSectionState();
}

class _SliderSectionState extends State<SliderSection>
    implements ConfigSection {
  bool _loading = true, _sliderEn = false, _keyboardBind = false;
  final Map<String, TextEditingController> _sliderCtrl = {};

  // diva 只有 cell1-8，其余 chusan/chuni 为 32 格
  int get _cellCount => widget.gameType == 'diva' ? 8 : 32;

  @override
  void initState() {
    super.initState();
    for (int i = 1; i <= _cellCount; i++) {
      _sliderCtrl['cell$i'] = TextEditingController();
    }
    _load();
  }

  @override
  void dispose() {
    for (final c in _sliderCtrl.values) {
      c.dispose();
    }
    super.dispose();
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    try {
      final s = (await IniReader.load(widget.projectPath))?.section('slider');
      if (s != null) {
        _sliderEn = s.rawGetOrDefault('enable') == '1';
        for (final e in _sliderCtrl.entries) {
          final v = s.rawGet(e.key);
          if (v != null && v.isNotEmpty) {
            e.value.text = v;
            if (v != '0x00') _keyboardBind = true;
          }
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
    final m = <String, String>{'enable': _sliderEn ? '1' : '0'};
    if (_keyboardBind) m.addAll(_sliderCtrl.map((k, v) => MapEntry(k, v.text)));
    return {'slider': m};
  }

  Widget _block(String label, TextEditingController c, Color active) {
    final name = VKMapper.parse(c.text);
    final has = c.text.isNotEmpty && c.text != '0x00';
    final t = FluentTheme.of(context);
    final borderColor = has
        ? t.accentColor
        : t.resources.surfaceStrokeColorDefault;
    final bgColor = has ? active : t.micaBackgroundColor.withValues(alpha: 0.5);
    final textColor = has ? Colors.black : Colors.grey;

    return Expanded(
      child: GestureDetector(
        onTap: () =>
            VKMapper.scan(context, (hex) => setState(() => c.text = hex)),
        child: Container(
          margin: const EdgeInsets.all(1.5),
          decoration: BoxDecoration(
            color: bgColor,
            borderRadius: BorderRadius.circular(2),
            border: Border.all(color: borderColor, width: 0.5),
          ),
          child: Center(
            child: Padding(
              padding: const EdgeInsets.all(1),
              child: Column(
                mainAxisAlignment: MainAxisAlignment.center,
                children: [
                  FittedBox(
                    fit: BoxFit.contain,
                    child: Text(
                      label,
                      style: TextStyle(
                        fontSize: 12,
                        fontWeight: FontWeight.bold,
                        color: textColor,
                      ),
                    ),
                  ),
                  if (has)
                    FittedBox(
                      fit: BoxFit.contain,
                      child: Text(
                        name,
                        style: TextStyle(
                          fontSize: 10,
                          fontWeight: FontWeight.w600,
                          color: Colors.black.withValues(alpha: 0.8),
                        ),
                      ),
                    ),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    if (_loading) return const SizedBox.shrink();
    final kw = widget.searchKeyword;
    if (kw.isNotEmpty && !'slider cell'.contains(kw.toLowerCase())) {
      return const SizedBox.shrink();
    }

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Row(
          children: [
            ToggleSwitch(
              checked: _sliderEn,
              onChanged: (v) => setState(() => _sliderEn = v),
              content: const Text('Slider Emulation'),
            ),
            const SizedBox(width: 24),
            ToggleSwitch(
              checked: _keyboardBind,
              onChanged: (v) {
                setState(() {
                  _keyboardBind = v;
                  if (!v) {
                    for (final c in _sliderCtrl.values) {
                      c.clear();
                    }
                  }
                });
              },
              content: const Text('Keyboard Bind'),
            ),
          ],
        ),
        if (_keyboardBind)
          Padding(
            padding: const EdgeInsets.only(top: 16),
            child: Column(
              children: [
                if (_cellCount == 32)
                  ...List.generate(
                    2,
                    (row) => Row(
                      children: List.generate(16, (col) {
                        final n = (15 - col) * 2 + (row + 1);
                        return _block(
                          '$n',
                          _sliderCtrl['cell$n']!,
                          const Color(0xFFFFBF00).withValues(alpha: 0.6),
                        );
                      }),
                    ),
                  )
                else
                  Row(
                    children: [
                      for (int i = 1; i <= 8; i++)
                        _block(
                          '$i',
                          _sliderCtrl['cell$i']!,
                          const Color(0xFFFFBF00).withValues(alpha: 0.6),
                        ),
                    ],
                  ),
              ],
            ),
          ),
      ],
    );
  }
}
