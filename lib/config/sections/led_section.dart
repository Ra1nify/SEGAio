import 'package:fluent_ui/fluent_ui.dart';
import '../../shared/ini_reader.dart';
import '../section_widget.dart';
import '../setting_field.dart';

/// 板卡 LED 开关 — [led15093] / [led15070] / [led15083] / [led15094]
/// 只负责板卡 emulation 开关（apm3/fgo 的 led15093 另有 portNo1），
/// 输出方式（pipe/serial 等）在 [led] 卡片中单独配置。
class LedSection extends StatefulWidget {
  final String projectPath;
  final String searchKeyword;
  final String boardName; // "led15093", "led15070", "led15083", "led15094"
  final String gameType;
  const LedSection({
    super.key,
    required this.projectPath,
    this.searchKeyword = '',
    required this.boardName,
    this.gameType = '',
  });
  @override
  State<LedSection> createState() => _LedSectionState();
}

class _LedSectionState extends State<LedSection> implements ConfigSection {
  bool _loading = true, _boardEnable = false;
  int _portNo1 = 17;

  // apm3/fgo 的 led15093 有 portNo1
  bool get _showPortNo1 =>
      widget.boardName == 'led15093' &&
      ['apm3', 'fgo'].contains(widget.gameType);

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    try {
      final s = (await IniReader.load(
        widget.projectPath,
      ))?.section(widget.boardName);
      if (s != null) {
        _boardEnable = s.rawGetOrDefault('enable') == '1';
        _portNo1 = s.getInt('portNo1', 17);
      }
    } finally {
      if (mounted) setState(() => _loading = false);
    }
  }

  @override
  void reloadData() => _load();

  @override
  Map<String, Map<String, String>> getConfigData() {
    final board = <String, String>{'enable': _boardEnable ? '1' : '0'};
    if (_showPortNo1) board['portNo1'] = _portNo1.toString();
    return {widget.boardName: board};
  }

  @override
  Widget build(BuildContext context) {
    if (_loading) return const SizedBox.shrink();
    final kw = widget.searchKeyword;
    if (kw.isNotEmpty &&
        !'LED Board Emulation'.toLowerCase().contains(kw.toLowerCase()) &&
        !_showPortNo1) {
      return const SizedBox.shrink();
    }

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        SwitchField(
          projectPath: widget.projectPath,
          section: widget.boardName,
          field: 'enable',
          label: 'LED Board Emulation',
          value: _boardEnable,
          onChanged: (v) => setState(() => _boardEnable = v),
          searchKeyword: kw,
        ),
        if (_showPortNo1)
          SettingField(
            projectPath: widget.projectPath,
            section: widget.boardName,
            field: 'portNo1',
            label: 'Port Number 1',
            searchKeyword: kw,
            child: SizedBox(
              width: 160,
              child: NumberBox<int>(
                value: _portNo1,
                onChanged: (v) {
                  if (v != null) setState(() => _portNo1 = v);
                },
                min: 1,
                max: 255,
                mode: SpinButtonPlacementMode.inline,
              ),
            ),
          ),
      ],
    );
  }
}
