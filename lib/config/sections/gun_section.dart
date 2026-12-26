import 'package:fluent_ui/fluent_ui.dart';
import '../../shared/ini_reader.dart';
import '../section_widget.dart';
import '../setting_field.dart';

class GunSection extends StatefulWidget {
  final String projectPath;
  final String searchKeyword;
  const GunSection({
    super.key,
    required this.projectPath,
    this.searchKeyword = '',
  });
  @override
  State<GunSection> createState() => _GunSectionState();
}

class _GunSectionState extends State<GunSection> implements ConfigSection {
  bool _loading = true, _enable = false;
  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    try {
      final s = (await IniReader.load(widget.projectPath))?.section('gun');
      if (s != null) _enable = s.getBool('enable');
    } finally {
      if (mounted) setState(() => _loading = false);
    }
  }

  @override
  void reloadData() => _load();
  @override
  Map<String, Map<String, String>> getConfigData() => {
    'gun': {'enable': _enable ? '1' : '0'},
  };
  @override
  Widget build(BuildContext context) {
    if (_loading) return const SizedBox.shrink();
    return SwitchField(
      projectPath: widget.projectPath,
      section: 'gun',
      field: 'enable',
      label: 'Enable Gun Board (G.SENSE HDZ)',
      value: _enable,
      onChanged: (v) => setState(() => _enable = v),
      searchKeyword: widget.searchKeyword,
    );
  }
}
