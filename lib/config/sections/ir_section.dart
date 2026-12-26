import 'package:fluent_ui/fluent_ui.dart';
import '../../shared/ini_reader.dart';
import '../../shared/vk.dart';
import '../section_widget.dart';

/// [ir] — IR 传感器按键绑定（chusan / chuni 的空气台）
class IrSection extends StatefulWidget {
  final String projectPath;
  final String searchKeyword;
  const IrSection({
    super.key,
    required this.projectPath,
    this.searchKeyword = '',
  });
  @override
  State<IrSection> createState() => _IrSectionState();
}

class _IrSectionState extends State<IrSection> implements ConfigSection {
  bool _loading = true;
  final Map<String, TextEditingController> _irCtrl = {};

  @override
  void initState() {
    super.initState();
    for (int i = 1; i <= 6; i++) {
      _irCtrl['ir$i'] = TextEditingController();
    }
    _load();
  }

  @override
  void dispose() {
    for (final c in _irCtrl.values) {
      c.dispose();
    }
    super.dispose();
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    try {
      final s = (await IniReader.load(widget.projectPath))?.section('ir');
      if (s != null) {
        for (final e in _irCtrl.entries) {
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
    'ir': _irCtrl.map((k, v) => MapEntry(k, v.text)),
  };

  Widget _cell(TextEditingController ctrl) {
    final t = FluentTheme.of(context);
    final has = ctrl.text.isNotEmpty && ctrl.text != '0x00';
    return Expanded(
      child: GestureDetector(
        onTap: () =>
            VKMapper.scan(context, (hex) => setState(() => ctrl.text = hex)),
        child: Container(
          margin: const EdgeInsets.all(1.5),
          height: 34,
          decoration: BoxDecoration(
            color: has
                ? const Color(0xFF00FFFF).withValues(alpha: 0.18)
                : t.micaBackgroundColor.withValues(alpha: 0.5),
            borderRadius: BorderRadius.circular(3),
            border: Border.all(
              color: has
                  ? const Color(0xFF00FFFF)
                  : t.resources.surfaceStrokeColorDefault,
              width: 0.5,
            ),
          ),
          child: Center(
            child: FittedBox(
              fit: BoxFit.contain,
              child: Text(
                has ? VKMapper.parse(ctrl.text) : '—',
                style: TextStyle(
                  fontSize: 11,
                  fontWeight: FontWeight.w600,
                  color: has ? const Color(0xFF00FFFF) : Colors.grey,
                ),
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
    if (kw.isNotEmpty && !'ir air'.contains(kw.toLowerCase())) {
      return const SizedBox.shrink();
    }

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Row(
          children: [
            for (int i = 6; i >= 1; i--) ...[
              Expanded(
                child: Column(
                  children: [
                    _cell(_irCtrl['ir$i']!),
                    const SizedBox(height: 2),
                    Text(
                      'AIR $i',
                      style: TextStyle(fontSize: 10, color: Colors.grey),
                    ),
                  ],
                ),
              ),
            ],
          ],
        ),
      ],
    );
  }
}
