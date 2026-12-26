import 'package:fluent_ui/fluent_ui.dart';
import '../../shared/ini_reader.dart';
import '../section_widget.dart';
import '../setting_field.dart';

/// [sram] — SRAM 存储模拟 (sekito / cxb)
class SramSection extends StatefulWidget {
  final String projectPath;
  final String searchKeyword;
  const SramSection({
    super.key,
    required this.projectPath,
    this.searchKeyword = '',
  });
  @override
  State<SramSection> createState() => _SramSectionState();
}

class _SramSectionState extends State<SramSection> implements ConfigSection {
  bool _loading = true;
  final _pathCtrl = TextEditingController();

  @override
  void initState() {
    super.initState();
    _load();
  }

  @override
  void dispose() {
    _pathCtrl.dispose();
    super.dispose();
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    try {
      final s = (await IniReader.load(widget.projectPath))?.section('sram');
      if (s != null) _pathCtrl.text = s.getString('path');
    } finally {
      if (mounted) setState(() => _loading = false);
    }
  }

  @override
  void reloadData() => _load();

  @override
  Map<String, Map<String, String>> getConfigData() => {
    'sram': {'path': _pathCtrl.text},
  };

  @override
  Widget build(BuildContext context) {
    if (_loading) return const SizedBox.shrink();
    final kw = widget.searchKeyword;
    return SettingField(
      projectPath: widget.projectPath,
      section: 'sram',
      field: 'path',
      label: 'SRAM File Path',
      searchKeyword: kw,
      child: TextBox(
        controller: _pathCtrl,
        placeholder: 'e.g. appdata/sram.bin',
      ),
    );
  }
}
