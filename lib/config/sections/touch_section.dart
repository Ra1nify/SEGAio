import 'package:fluent_ui/fluent_ui.dart';
import '../../shared/ini_reader.dart';
import '../../shared/vk.dart';
import '../section_widget.dart';
import '../setting_field.dart';

/// [touch] — 触摸屏设置
/// 通用机型(apm3/cm/diva/fgo/mercury): enable / remap / cursor
/// mai2: p1Enable / p2Enable / p1DebugInput / p2DebugInput / p1TouchA1–E8 / p2TouchA1–E8
class TouchSection extends StatefulWidget {
  final String projectPath;
  final String searchKeyword;
  final String gameType;
  const TouchSection({
    super.key,
    required this.projectPath,
    this.searchKeyword = '',
    this.gameType = '',
  });
  @override
  State<TouchSection> createState() => _TouchSectionState();
}

class _TouchSectionState extends State<TouchSection> implements ConfigSection {
  bool _loading = true;
  bool _enable = true, _remap = true, _cursor = true;
  bool _p1Enable = true, _p2Enable = true, _p1Debug = false, _p2Debug = false;
  final Map<String, TextEditingController> _touchCtrl = {};

  bool get _isMai2 => widget.gameType == 'mai2';

  @override
  void initState() {
    super.initState();
    if (_isMai2) {
      for (final p in ['p1', 'p2']) {
        for (final row in ['A', 'B', 'C', 'D', 'E']) {
          for (int c = 1; c <= 8; c++) {
            _touchCtrl['${p}Touch$row$c'] = TextEditingController();
          }
        }
      }
    }
    _load();
  }

  @override
  void dispose() {
    for (final c in _touchCtrl.values) {
      c.dispose();
    }
    super.dispose();
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    try {
      final s = (await IniReader.load(widget.projectPath))?.section('touch');
      if (s != null) {
        if (_isMai2) {
          _p1Enable = s.rawGetOrDefault('p1Enable', '1') == '1';
          _p2Enable = s.rawGetOrDefault('p2Enable', '1') == '1';
          _p1Debug = s.getString('p1DebugInput') == '1';
          _p2Debug = s.getString('p2DebugInput') == '1';
          for (final e in _touchCtrl.entries) {
            final v = s.rawGet(e.key);
            if (v != null && v.isNotEmpty) e.value.text = v;
          }
        } else {
          _enable = s.rawGetOrDefault('enable', '1') == '1';
          _remap = s.rawGetOrDefault('remap', '1') == '1';
          _cursor = s.rawGetOrDefault('cursor', '1') == '1';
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
    final m = <String, String>{};
    if (_isMai2) {
      m['p1Enable'] = _p1Enable ? '1' : '0';
      m['p2Enable'] = _p2Enable ? '1' : '0';
      if (_p1Debug) m['p1DebugInput'] = '1';
      if (_p2Debug) m['p2DebugInput'] = '1';
      m.addAll(_touchCtrl.map((k, v) => MapEntry(k, v.text)));
    } else {
      m['enable'] = _enable ? '1' : '0';
      m['remap'] = _remap ? '1' : '0';
      m['cursor'] = _cursor ? '1' : '0';
    }
    return {'touch': m};
  }

  @override
  Widget build(BuildContext context) {
    if (_loading) return const SizedBox.shrink();
    final kw = widget.searchKeyword;
    if (kw.isNotEmpty && !'touch sensor debug'.contains(kw.toLowerCase())) {
      return const SizedBox.shrink();
    }

    if (!_isMai2) {
      return Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          SwitchField(
            projectPath: widget.projectPath,
            section: 'touch',
            field: 'enable',
            label: 'Enable Touch Screen',
            value: _enable,
            onChanged: (v) => setState(() => _enable = v),
            searchKeyword: kw,
          ),
          SwitchField(
            projectPath: widget.projectPath,
            section: 'touch',
            field: 'remap',
            label: 'Remap Touch Input',
            value: _remap,
            onChanged: (v) => setState(() => _remap = v),
            searchKeyword: kw,
          ),
          SwitchField(
            projectPath: widget.projectPath,
            section: 'touch',
            field: 'cursor',
            label: 'Show Cursor',
            value: _cursor,
            onChanged: (v) => setState(() => _cursor = v),
            searchKeyword: kw,
          ),
        ],
      );
    }

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Row(
          children: [
            SwitchField(
              projectPath: widget.projectPath,
              section: 'touch',
              field: 'p1Enable',
              label: 'Player 1 Touch',
              value: _p1Enable,
              onChanged: (v) => setState(() => _p1Enable = v),
              searchKeyword: kw,
            ),
            const SizedBox(width: 32),
            SwitchField(
              projectPath: widget.projectPath,
              section: 'touch',
              field: 'p2Enable',
              label: 'Player 2 Touch',
              value: _p2Enable,
              onChanged: (v) => setState(() => _p2Enable = v),
              searchKeyword: kw,
            ),
          ],
        ),
        Row(
          children: [
            SwitchField(
              projectPath: widget.projectPath,
              section: 'touch',
              field: 'p1DebugInput',
              label: 'P1 Debug Input',
              value: _p1Debug,
              onChanged: (v) => setState(() => _p1Debug = v),
              searchKeyword: kw,
            ),
            const SizedBox(width: 32),
            SwitchField(
              projectPath: widget.projectPath,
              section: 'touch',
              field: 'p2DebugInput',
              label: 'P2 Debug Input',
              value: _p2Debug,
              onChanged: (v) => setState(() => _p2Debug = v),
              searchKeyword: kw,
            ),
          ],
        ),
        const SizedBox(height: 8),
        Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Expanded(child: _buildGrid('p1', 'Player 1')),
            const SizedBox(width: 20),
            Expanded(child: _buildGrid('p2', 'Player 2')),
          ],
        ),
      ],
    );
  }

  Widget _buildGrid(String prefix, String title) {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Text(title, style: const TextStyle(fontWeight: FontWeight.w600)),
        const SizedBox(height: 4),
        for (final row in ['A', 'B', 'C', 'D', 'E'])
          Row(
            children: [
              SizedBox(
                width: 18,
                child: Text(row, style: const TextStyle(fontSize: 11)),
              ),
              for (int c = 1; c <= 8; c++)
                Expanded(child: _cell('${prefix}Touch$row$c')),
            ],
          ),
      ],
    );
  }

  Widget _cell(String key) {
    final ctrl = _touchCtrl[key]!;
    final t = FluentTheme.of(context);
    final has = ctrl.text.isNotEmpty && ctrl.text != '0x00';
    return GestureDetector(
      onTap: () =>
          VKMapper.scan(context, (hex) => setState(() => ctrl.text = hex)),
      child: Container(
        margin: const EdgeInsets.all(1),
        height: 26,
        decoration: BoxDecoration(
          color: has
              ? t.accentColor.withValues(alpha: 0.15)
              : t.micaBackgroundColor.withValues(alpha: 0.5),
          borderRadius: BorderRadius.circular(3),
          border: Border.all(
            color: has ? t.accentColor : t.resources.surfaceStrokeColorDefault,
            width: 0.5,
          ),
        ),
        child: Center(
          child: FittedBox(
            fit: BoxFit.contain,
            child: Text(
              has ? VKMapper.parse(ctrl.text) : key.substring(key.length - 2),
              style: TextStyle(
                fontSize: 10,
                fontWeight: FontWeight.w600,
                color: has ? t.accentColor : Colors.grey,
              ),
            ),
          ),
        ),
      ),
    );
  }
}
