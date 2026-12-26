import 'package:fluent_ui/fluent_ui.dart';
import '../../shared/ini_reader.dart';
import '../section_widget.dart';
import '../setting_field.dart';

/// [keychip] — Keychip 设置（apm3/ekt/sekito 有 platformId，idac/tokyo 有 region，cxb 有 billing*）
class BoardSection extends StatefulWidget {
  final String projectPath;
  final String searchKeyword;
  final String gameType;
  const BoardSection({
    super.key,
    required this.projectPath,
    this.searchKeyword = '',
    this.gameType = '',
  });
  @override
  State<BoardSection> createState() => _BoardSectionState();
}

class _BoardSectionState extends State<BoardSection> implements ConfigSection {
  final _idCtrl = TextEditingController();
  final _subnetCtrl = TextEditingController();
  final _platformIdCtrl = TextEditingController();
  final _billingCaCtrl = TextEditingController();
  final _billingPubCtrl = TextEditingController();
  bool _loading = true;
  int _region = 4, _billingType = 0;
  String? _idErr, _subnetErr;

  bool get _showPlatformId =>
      ['apm3', 'ekt', 'sekito'].contains(widget.gameType);
  bool get _showRegion => ['idac', 'tokyo'].contains(widget.gameType);
  bool get _showBilling => widget.gameType == 'cxb';

  @override
  void initState() {
    super.initState();
    _load();
  }

  @override
  void dispose() {
    for (final c in [
      _idCtrl,
      _subnetCtrl,
      _platformIdCtrl,
      _billingCaCtrl,
      _billingPubCtrl,
    ]) {
      c.dispose();
    }
    super.dispose();
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    try {
      final s = (await IniReader.load(widget.projectPath))?.section('keychip');
      if (s != null) {
        _idCtrl.text = s.getString('id');
        _subnetCtrl.text = s.getString('subnet');
        _platformIdCtrl.text = s.getString('platformId');
        _region = s.getInt('region', 4);
        _billingCaCtrl.text = s.getString('billingCa');
        _billingPubCtrl.text = s.getString('billingPub');
        _billingType = s.getInt('billingType');
      }
      _validate();
    } finally {
      if (mounted) setState(() => _loading = false);
    }
  }

  @override
  void reloadData() => _load();

  void _validate() {
    setState(() {
      _idErr =
          !RegExp(r'^A\d{2}[EX]-(01|20)[ABCDEU]\d{8}$').hasMatch(_idCtrl.text)
          ? 'Format: A69E-01A88888888'
          : null;
      _subnetErr =
          !RegExp(
            r'^\d{1,3}\.\d{1,3}\.\d{1,3}\.\d{1,3}$',
          ).hasMatch(_subnetCtrl.text)
          ? 'Invalid IP'
          : null;
    });
  }

  @override
  Map<String, Map<String, String>> getConfigData() {
    final kc = <String, String>{'id': _idCtrl.text, 'subnet': _subnetCtrl.text};
    if (_showPlatformId) kc['platformId'] = _platformIdCtrl.text;
    if (_showRegion) kc['region'] = _region.toString();
    if (_showBilling) {
      kc['billingCa'] = _billingCaCtrl.text;
      kc['billingPub'] = _billingPubCtrl.text;
      kc['billingType'] = _billingType.toString();
    }
    return {'keychip': kc};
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
          section: 'keychip',
          field: 'id',
          label: 'Keychip ID',
          searchKeyword: kw,
          error: _idErr,
          child: TextBox(controller: _idCtrl, onChanged: (_) => _validate()),
        ),
        SettingField(
          projectPath: widget.projectPath,
          section: 'keychip',
          field: 'subnet',
          label: 'Subnet Mask',
          searchKeyword: kw,
          error: _subnetErr,
          child: TextBox(
            controller: _subnetCtrl,
            onChanged: (_) => _validate(),
          ),
        ),
        if (_showPlatformId)
          SettingField(
            projectPath: widget.projectPath,
            section: 'keychip',
            field: 'platformId',
            label: 'Platform ID',
            searchKeyword: kw,
            child: TextBox(controller: _platformIdCtrl, placeholder: 'ACA1'),
          ),
        if (_showRegion)
          SettingField(
            projectPath: widget.projectPath,
            section: 'keychip',
            field: 'region',
            label: 'Region',
            searchKeyword: kw,
            child: SizedBox(
              width: 160,
              child: ComboBox<int>(
                value: _region,
                items: const [
                  ComboBoxItem(value: 1, child: Text('1: JPN')),
                  ComboBoxItem(value: 4, child: Text('4: EXP')),
                ],
                onChanged: (v) => setState(() => _region = v!),
              ),
            ),
          ),
        if (_showBilling) ...[
          // cxb: 计费证书
          SettingField(
            projectPath: widget.projectPath,
            section: 'keychip',
            field: 'billingCa',
            label: 'Billing CA Path',
            searchKeyword: kw,
            child: TextBox(
              controller: _billingCaCtrl,
              placeholder: '../DEVICE/ca.crt',
            ),
          ),
          SettingField(
            projectPath: widget.projectPath,
            section: 'keychip',
            field: 'billingPub',
            label: 'Billing Public Key Path',
            searchKeyword: kw,
            child: TextBox(
              controller: _billingPubCtrl,
              placeholder: '../DEVICE/billing.pub',
            ),
          ),
          SettingField(
            projectPath: widget.projectPath,
            section: 'keychip',
            field: 'billingType',
            label: 'Billing Type',
            searchKeyword: kw,
            child: SizedBox(
              width: 160,
              child: NumberBox<int>(
                value: _billingType,
                onChanged: (v) {
                  if (v != null) setState(() => _billingType = v);
                },
                min: 0,
                max: 3,
                mode: SpinButtonPlacementMode.inline,
              ),
            ),
          ),
        ],
      ],
    );
  }
}
