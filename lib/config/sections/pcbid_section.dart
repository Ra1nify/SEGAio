import 'package:fluent_ui/fluent_ui.dart';
import '../../shared/ini_reader.dart';
import '../section_widget.dart';
import '../setting_field.dart';

/// [pcbid] — Windows 主机名（ALLS MAIN ID）
class PcbidSection extends StatefulWidget {
  final String projectPath;
  final String searchKeyword;
  const PcbidSection({
    super.key,
    required this.projectPath,
    this.searchKeyword = '',
  });
  @override
  State<PcbidSection> createState() => _PcbidSectionState();
}

class _PcbidSectionState extends State<PcbidSection> implements ConfigSection {
  bool _loading = true;
  final _serialNoCtrl = TextEditingController();
  String? _err;

  @override
  void initState() {
    super.initState();
    _load();
  }

  @override
  void dispose() {
    _serialNoCtrl.dispose();
    super.dispose();
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    try {
      final s = (await IniReader.load(widget.projectPath))?.section('pcbid');
      if (s != null) _serialNoCtrl.text = s.getString('serialNo');
      _validate();
    } finally {
      if (mounted) setState(() => _loading = false);
    }
  }

  void _validate() {
    setState(() {
      _err = !RegExp(r'^[A-Z0-9]+$').hasMatch(_serialNoCtrl.text)
          ? 'Invalid PCBID'
          : null;
    });
  }

  @override
  void reloadData() => _load();

  @override
  Map<String, Map<String, String>> getConfigData() => {
    'pcbid': {'serialNo': _serialNoCtrl.text},
  };

  @override
  Widget build(BuildContext context) {
    if (_loading) return const SizedBox.shrink();
    final kw = widget.searchKeyword;
    return SettingField(
      projectPath: widget.projectPath,
      section: 'pcbid',
      field: 'serialNo',
      label: 'PCBID SerialNo',
      searchKeyword: kw,
      error: _err,
      child: TextBox(controller: _serialNoCtrl, onChanged: (_) => _validate()),
    );
  }
}
