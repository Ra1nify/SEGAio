import 'package:fluent_ui/fluent_ui.dart';
import '../../shared/ini_reader.dart';
import '../section_widget.dart';
import '../setting_field.dart';

/// [dns] — 服务器地址（idac 有 router、cxb 有 title）
class NetworkSection extends StatefulWidget {
  final String projectPath;
  final String searchKeyword;
  final String gameType;
  const NetworkSection({
    super.key,
    required this.projectPath,
    this.searchKeyword = '',
    this.gameType = '',
  });
  @override
  State<NetworkSection> createState() => _NetworkSectionState();
}

class _NetworkSectionState extends State<NetworkSection>
    implements ConfigSection {
  final _dnsCtrl = TextEditingController();
  final _routerCtrl = TextEditingController();
  final _titleCtrl = TextEditingController();
  final _aimedbCtrl = TextEditingController();
  bool _loading = true;
  String _dnsPreset = 'Custom';
  static const _presets = {
    'Local': '127.0.0.1',
    'Aqua': 'aime.my-aqua.net',
    'AquaNet': 'aquadx.hydev.org',
    'RinNET': 'aqua.naominet.live',
    'MuNET': 'play.mumur.net',
    'Yuzu-net': 'aime.yuzunet.cn',
    'Custom': '',
  };

  bool get _showRouter => widget.gameType == 'idac'; // idac 有 dns.router
  bool get _showTitle => widget.gameType == 'cxb'; // cxb 有 dns.title
  bool get _showAimedb => widget.gameType == 'chusan'; // chusan 有 dns.aimedb

  @override
  void initState() {
    super.initState();
    _load();
  }

  @override
  void dispose() {
    _dnsCtrl.dispose();
    _routerCtrl.dispose();
    _titleCtrl.dispose();
    _aimedbCtrl.dispose();
    super.dispose();
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    try {
      final dns = (await IniReader.load(widget.projectPath))?.section('dns');
      if (dns != null) {
        final v = dns.getString('default');
        _dnsCtrl.text = v;
        _dnsPreset = 'Custom';
        _presets.forEach((k, p) {
          if (v == p && k != 'Custom') _dnsPreset = k;
        });
        _routerCtrl.text = dns.getString('router');
        _titleCtrl.text = dns.getString('title');
        _aimedbCtrl.text = dns.getString('aimedb');
      }
    } finally {
      if (mounted) setState(() => _loading = false);
    }
  }

  @override
  void reloadData() => _load();

  @override
  Map<String, Map<String, String>> getConfigData() {
    final m = <String, String>{'default': _dnsCtrl.text};
    if (_showRouter) m['router'] = _routerCtrl.text;
    if (_showTitle) m['title'] = _titleCtrl.text;
    if (_showAimedb) m['aimedb'] = _aimedbCtrl.text;
    return {'dns': m};
  }

  @override
  Widget build(BuildContext context) {
    if (_loading) return const SizedBox.shrink();
    final kw = widget.searchKeyword;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        SettingField(
          projectPath: widget.projectPath,
          section: 'dns',
          field: 'default',
          label: 'Server Address',
          searchKeyword: kw,
          child: Row(
            children: [
              SizedBox(
                width: 140,
                child: ComboBox<String>(
                  value: _dnsPreset,
                  items: _presets.keys
                      .map((e) => ComboBoxItem(value: e, child: Text(e)))
                      .toList(),
                  onChanged: (v) => setState(() {
                    _dnsPreset = v!;
                    if (v != 'Custom') _dnsCtrl.text = _presets[v]!;
                  }),
                ),
              ),
              const SizedBox(width: 8),
              Expanded(
                child: TextBox(
                  controller: _dnsCtrl,
                  placeholder: '127.0.0.1',
                  enabled: _dnsPreset == 'Custom',
                ),
              ),
            ],
          ),
        ),
        if (_showRouter)
          SettingField(
            projectPath: widget.projectPath,
            section: 'dns',
            field: 'router',
            label: 'Router Address',
            searchKeyword: kw,
            child: TextBox(controller: _routerCtrl, placeholder: '10.0.0.254'),
          ),
        if (_showTitle)
          SettingField(
            projectPath: widget.projectPath,
            section: 'dns',
            field: 'title',
            label: 'Title Server URL',
            searchKeyword: kw,
            child: TextBox(
              controller: _titleCtrl,
              placeholder: 'https://127.0.0.1:9002',
            ),
          ),
        if (_showAimedb)
          SettingField(
            projectPath: widget.projectPath,
            section: 'dns',
            field: 'aimedb',
            label: 'AimeDB Address',
            searchKeyword: kw,
            child: TextBox(
              controller: _aimedbCtrl,
              placeholder: 'e.g. https://aime.example.com',
            ),
          ),
      ],
    );
  }
}
