import 'package:fluent_ui/fluent_ui.dart';
import '../../shared/ini_reader.dart';
import '../section_widget.dart';
import '../setting_field.dart';

/// [netenv] — 模拟理想 LAN 环境
class NetenvSection extends StatefulWidget {
  final String projectPath;
  final String searchKeyword;
  const NetenvSection({
    super.key,
    required this.projectPath,
    this.searchKeyword = '',
  });
  @override
  State<NetenvSection> createState() => _NetenvSectionState();
}

class _NetenvSectionState extends State<NetenvSection>
    implements ConfigSection {
  bool _loading = true, _enable = true;
  double _suffix = 11.0;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    try {
      final s = (await IniReader.load(widget.projectPath))?.section('netenv');
      if (s != null) {
        _enable = s.rawGetOrDefault('enable', '1') == '1';
        _suffix =
            int.tryParse(s.rawGetOrDefault('addrSuffix', '11'))?.toDouble() ??
            11.0;
      }
    } finally {
      if (mounted) setState(() => _loading = false);
    }
  }

  @override
  void reloadData() => _load();

  @override
  Map<String, Map<String, String>> getConfigData() => {
    'netenv': {
      'enable': _enable ? '1' : '0',
      'addrSuffix': _suffix.toInt().toString(),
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
          section: 'netenv',
          field: 'enable',
          label: 'Enable NetEnv',
          value: _enable,
          onChanged: (v) => setState(() => _enable = v),
          searchKeyword: kw,
        ),
        SettingField(
          projectPath: widget.projectPath,
          section: 'netenv',
          field: 'addrSuffix',
          label: 'IP Suffix: ${_suffix.toInt()}',
          searchKeyword: kw,
          child: Slider(
            value: _suffix,
            min: 2,
            max: 254,
            onChanged: _enable ? (v) => setState(() => _suffix = v) : null,
          ),
        ),
      ],
    );
  }
}
