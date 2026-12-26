import 'package:fluent_ui/fluent_ui.dart';
import '../../shared/ini_reader.dart';
import '../section_widget.dart';
import '../setting_field.dart';

/// 简单的「enable 开关」section 基类：子类提供 section 名、标签及字段访问器
abstract class _EnableSectionState<T extends StatefulWidget> extends State<T>
    implements ConfigSection {
  bool _loading = true, _enable = false;

  String get sectionName;
  String get enableLabel;
  String get projectPath;
  String get searchKeyword;

  Future<void> load() async {
    setState(() => _loading = true);
    try {
      final s = (await IniReader.load(projectPath))?.section(sectionName);
      if (s != null) _enable = s.rawGetOrDefault('enable', '1') == '1';
    } finally {
      if (mounted) setState(() => _loading = false);
    }
  }

  @override
  void reloadData() => load();

  @override
  Map<String, Map<String, String>> getConfigData() => {
    sectionName: {'enable': _enable ? '1' : '0'},
  };

  @override
  Widget build(BuildContext context) {
    if (_loading) return const SizedBox.shrink();
    return SwitchField(
      projectPath: projectPath,
      section: sectionName,
      field: 'enable',
      label: enableLabel,
      value: _enable,
      onChanged: (v) => setState(() => _enable = v),
      searchKeyword: searchKeyword,
    );
  }
}

class UnitySection extends StatefulWidget {
  final String projectPath;
  final String searchKeyword;
  const UnitySection({
    super.key,
    required this.projectPath,
    this.searchKeyword = '',
  });
  @override
  State<UnitySection> createState() => _UnitySectionState();
}

class _UnitySectionState extends State<UnitySection> implements ConfigSection {
  bool _loading = true, _enable = false;
  final _targetCtrl = TextEditingController();
  @override
  void initState() {
    super.initState();
    _load();
  }

  @override
  void dispose() {
    _targetCtrl.dispose();
    super.dispose();
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    try {
      final s = (await IniReader.load(widget.projectPath))?.section('unity');
      if (s != null) {
        _enable = s.rawGetOrDefault('enable', '1') == '1';
        _targetCtrl.text = s.getString('targetAssembly');
      }
    } finally {
      if (mounted) setState(() => _loading = false);
    }
  }

  @override
  void reloadData() => _load();
  @override
  Map<String, Map<String, String>> getConfigData() => {
    'unity': {
      'enable': _enable ? '1' : '0',
      'targetAssembly': _targetCtrl.text,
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
          section: 'unity',
          field: 'enable',
          label: 'Enable Unity Hook',
          value: _enable,
          onChanged: (v) => setState(() => _enable = v),
          searchKeyword: kw,
        ),
        SettingField(
          projectPath: widget.projectPath,
          section: 'unity',
          field: 'targetAssembly',
          label: 'Target Assembly DLL',
          searchKeyword: kw,
          child: TextBox(
            controller: _targetCtrl,
            placeholder: 'Path to .NET DLL',
          ),
        ),
      ],
    );
  }
}

class FfbSection extends StatefulWidget {
  final String projectPath;
  final String searchKeyword;
  const FfbSection({
    super.key,
    required this.projectPath,
    this.searchKeyword = '',
  });
  @override
  State<FfbSection> createState() => _FfbSectionState();
}

class _FfbSectionState extends _EnableSectionState<FfbSection> {
  @override
  String get sectionName => 'ffb';
  @override
  String get enableLabel => 'Enable Force Feedback';
  @override
  String get projectPath => widget.projectPath;
  @override
  String get searchKeyword => widget.searchKeyword;
  @override
  void initState() {
    super.initState();
    load();
  }
}

class IndrunSection extends StatefulWidget {
  final String projectPath;
  final String searchKeyword;
  const IndrunSection({
    super.key,
    required this.projectPath,
    this.searchKeyword = '',
  });
  @override
  State<IndrunSection> createState() => _IndrunSectionState();
}

class _IndrunSectionState extends _EnableSectionState<IndrunSection> {
  @override
  String get sectionName => 'indrun';
  @override
  String get enableLabel => 'Enable IndRun Hooks';
  @override
  String get projectPath => widget.projectPath;
  @override
  String get searchKeyword => widget.searchKeyword;
  @override
  void initState() {
    super.initState();
    load();
  }
}

// ─────────────────────────────────────────────
// 以下为各游戏专属的小 section（多为 enable 开关）
// ─────────────────────────────────────────────

class RevioSection extends StatefulWidget {
  final String projectPath;
  final String searchKeyword;
  const RevioSection({
    super.key,
    required this.projectPath,
    this.searchKeyword = '',
  });
  @override
  State<RevioSection> createState() => _RevioSectionState();
}

class _RevioSectionState extends State<RevioSection> implements ConfigSection {
  bool _loading = true, _enable = true;
  final _testCtrl = TextEditingController();
  final _serviceCtrl = TextEditingController();
  final _coinCtrl = TextEditingController();
  final _upCtrl = TextEditingController();
  final _downCtrl = TextEditingController();
  final _cancelCtrl = TextEditingController();
  @override
  void initState() {
    super.initState();
    _load();
  }

  @override
  void dispose() {
    for (final c in [
      _testCtrl,
      _serviceCtrl,
      _coinCtrl,
      _upCtrl,
      _downCtrl,
      _cancelCtrl,
    ]) {
      c.dispose();
    }
    super.dispose();
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    try {
      final s = (await IniReader.load(widget.projectPath))?.section('revio');
      if (s != null) {
        _enable = s.rawGetOrDefault('enable', '1') == '1';
        _testCtrl.text = s.getString('test');
        _serviceCtrl.text = s.getString('service');
        _coinCtrl.text = s.getString('coin');
        _upCtrl.text = s.getString('up');
        _downCtrl.text = s.getString('down');
        _cancelCtrl.text = s.getString('cancel');
      }
    } finally {
      if (mounted) setState(() => _loading = false);
    }
  }

  @override
  void reloadData() => _load();
  @override
  Map<String, Map<String, String>> getConfigData() => {
    'revio': {
      'enable': _enable ? '1' : '0',
      'test': _testCtrl.text,
      'service': _serviceCtrl.text,
      'coin': _coinCtrl.text,
      'up': _upCtrl.text,
      'down': _downCtrl.text,
      'cancel': _cancelCtrl.text,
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
          section: 'revio',
          field: 'enable',
          label: 'Enable REV Input',
          value: _enable,
          onChanged: (v) => setState(() => _enable = v),
          searchKeyword: kw,
        ),
        VkKeyRow(label: 'TEST', controller: _testCtrl),
        VkKeyRow(label: 'SERVICE', controller: _serviceCtrl),
        VkKeyRow(label: 'COIN', controller: _coinCtrl),
        VkKeyRow(label: 'UP', controller: _upCtrl),
        VkKeyRow(label: 'DOWN', controller: _downCtrl),
        VkKeyRow(label: 'CANCEL', controller: _cancelCtrl),
      ],
    );
  }
}

class Y3WsSection extends StatefulWidget {
  final String projectPath;
  final String searchKeyword;
  final String gameType;
  const Y3WsSection({
    super.key,
    required this.projectPath,
    this.searchKeyword = '',
    this.gameType = '',
  });
  @override
  State<Y3WsSection> createState() => _Y3WsSectionState();
}

class _Y3WsSectionState extends State<Y3WsSection> implements ConfigSection {
  bool _loading = true, _enable = true;
  int _port = 3594;
  final _gameIdCtrl = TextEditingController();
  @override
  void initState() {
    super.initState();
    _load();
  }

  @override
  void dispose() {
    _gameIdCtrl.dispose();
    super.dispose();
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    try {
      final s = (await IniReader.load(widget.projectPath))?.section('y3ws');
      if (s != null) {
        _enable = s.rawGetOrDefault('enable', '1') == '1';
        _port = s.getInt('port', 3594);
        _gameIdCtrl.text = s.getString('gameId');
      }
    } finally {
      if (mounted) setState(() => _loading = false);
    }
  }

  @override
  void reloadData() => _load();
  @override
  Map<String, Map<String, String>> getConfigData() {
    final m = <String, String>{
      'enable': _enable ? '1' : '0',
      'port': _port.toString(),
    };
    if (widget.gameType == 'sekito') m['gameId'] = _gameIdCtrl.text;
    return {'y3ws': m};
  }

  @override
  Widget build(BuildContext context) {
    if (_loading) return const SizedBox.shrink();
    final kw = widget.searchKeyword;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        SwitchField(
          projectPath: widget.projectPath,
          section: 'y3ws',
          field: 'enable',
          label: 'Enable Y3 Web Server',
          value: _enable,
          onChanged: (v) => setState(() => _enable = v),
          searchKeyword: kw,
        ),
        SettingField(
          projectPath: widget.projectPath,
          section: 'y3ws',
          field: 'port',
          label: 'Port',
          searchKeyword: kw,
          child: SizedBox(
            width: 160,
            child: NumberBox<int>(
              value: _port,
              onChanged: (v) {
                if (v != null) setState(() => _port = v);
              },
              min: 1,
              max: 65535,
              mode: SpinButtonPlacementMode.inline,
            ),
          ),
        ),
        if (widget.gameType == 'sekito')
          SettingField(
            projectPath: widget.projectPath,
            section: 'y3ws',
            field: 'gameId',
            label: 'Game ID',
            searchKeyword: kw,
            child: TextBox(controller: _gameIdCtrl, placeholder: 'SDDD'),
          ),
      ],
    );
  }
}

class FlatPanelReaderSection extends StatefulWidget {
  final String projectPath;
  final String searchKeyword;
  const FlatPanelReaderSection({
    super.key,
    required this.projectPath,
    this.searchKeyword = '',
  });
  @override
  State<FlatPanelReaderSection> createState() => _FlatPanelReaderSectionState();
}

class _FlatPanelReaderSectionState
    extends _EnableSectionState<FlatPanelReaderSection> {
  @override
  String get sectionName => 'flatPanelReader';
  @override
  String get enableLabel => 'Enable Flat Panel Reader';
  @override
  String get projectPath => widget.projectPath;
  @override
  String get searchKeyword => widget.searchKeyword;
  @override
  void initState() {
    super.initState();
    load();
  }
}

class DeckReaderSection extends StatefulWidget {
  final String projectPath;
  final String searchKeyword;
  const DeckReaderSection({
    super.key,
    required this.projectPath,
    this.searchKeyword = '',
  });
  @override
  State<DeckReaderSection> createState() => _DeckReaderSectionState();
}

class _DeckReaderSectionState extends _EnableSectionState<DeckReaderSection> {
  @override
  String get sectionName => 'deckReader';
  @override
  String get enableLabel => 'Enable Deck Reader';
  @override
  String get projectPath => widget.projectPath;
  @override
  String get searchKeyword => widget.searchKeyword;
  @override
  void initState() {
    super.initState();
    load();
  }
}

class FtdiSection extends StatefulWidget {
  final String projectPath;
  final String searchKeyword;
  const FtdiSection({
    super.key,
    required this.projectPath,
    this.searchKeyword = '',
  });
  @override
  State<FtdiSection> createState() => _FtdiSectionState();
}

class _FtdiSectionState extends State<FtdiSection> implements ConfigSection {
  bool _loading = true, _enable = true;
  int _portNo = 17;
  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    try {
      final s = (await IniReader.load(widget.projectPath))?.section('ftdi');
      if (s != null) {
        _enable = s.rawGetOrDefault('enable', '1') == '1';
        _portNo = s.getInt('portNo', 17);
      }
    } finally {
      if (mounted) setState(() => _loading = false);
    }
  }

  @override
  void reloadData() => _load();
  @override
  Map<String, Map<String, String>> getConfigData() => {
    'ftdi': {'enable': _enable ? '1' : '0', 'portNo': _portNo.toString()},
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
          section: 'ftdi',
          field: 'enable',
          label: 'Enable FTDI UART',
          value: _enable,
          onChanged: (v) => setState(() => _enable = v),
          searchKeyword: kw,
        ),
        SettingField(
          projectPath: widget.projectPath,
          section: 'ftdi',
          field: 'portNo',
          label: 'Port Number',
          searchKeyword: kw,
          child: SizedBox(
            width: 160,
            child: NumberBox<int>(
              value: _portNo,
              onChanged: (v) {
                if (v != null) setState(() => _portNo = v);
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

class ElizabethSection extends StatefulWidget {
  final String projectPath;
  final String searchKeyword;
  const ElizabethSection({
    super.key,
    required this.projectPath,
    this.searchKeyword = '',
  });
  @override
  State<ElizabethSection> createState() => _ElizabethSectionState();
}

class _ElizabethSectionState extends _EnableSectionState<ElizabethSection> {
  @override
  String get sectionName => 'elizabeth';
  @override
  String get enableLabel => 'Enable Elizabeth Unit';
  @override
  String get projectPath => widget.projectPath;
  @override
  String get searchKeyword => widget.searchKeyword;
  @override
  void initState() {
    super.initState();
    load();
  }
}

class ZinputSection extends StatefulWidget {
  final String projectPath;
  final String searchKeyword;
  const ZinputSection({
    super.key,
    required this.projectPath,
    this.searchKeyword = '',
  });
  @override
  State<ZinputSection> createState() => _ZinputSectionState();
}

class _ZinputSectionState extends _EnableSectionState<ZinputSection> {
  @override
  String get sectionName => 'zinput';
  @override
  String get enableLabel => 'Enable Z-Input';
  @override
  String get projectPath => widget.projectPath;
  @override
  String get searchKeyword => widget.searchKeyword;
  @override
  void initState() {
    super.initState();
    load();
  }
}

class DsSection extends StatefulWidget {
  final String projectPath;
  final String searchKeyword;
  const DsSection({
    super.key,
    required this.projectPath,
    this.searchKeyword = '',
  });
  @override
  State<DsSection> createState() => _DsSectionState();
}

class _DsSectionState extends State<DsSection> implements ConfigSection {
  bool _loading = true;
  int _region = 4;
  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    try {
      final s = (await IniReader.load(widget.projectPath))?.section('ds');
      if (s != null) _region = s.getInt('region', 4);
    } finally {
      if (mounted) setState(() => _loading = false);
    }
  }

  @override
  void reloadData() => _load();
  @override
  Map<String, Map<String, String>> getConfigData() => {
    'ds': {'region': _region.toString()},
  };
  @override
  Widget build(BuildContext context) {
    if (_loading) return const SizedBox.shrink();
    final kw = widget.searchKeyword;
    return SettingField(
      projectPath: widget.projectPath,
      section: 'ds',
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
    );
  }
}

class MountSection extends StatefulWidget {
  final String projectPath;
  final String searchKeyword;
  const MountSection({
    super.key,
    required this.projectPath,
    this.searchKeyword = '',
  });
  @override
  State<MountSection> createState() => _MountSectionState();
}

class _MountSectionState extends State<MountSection> implements ConfigSection {
  bool _loading = true, _enable = true;
  int _delay = 1;
  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    try {
      final s = (await IniReader.load(widget.projectPath))?.section('mount');
      if (s != null) {
        _enable = s.rawGetOrDefault('enable', '1') == '1';
        _delay = s.getInt('delay', 1);
      }
    } finally {
      if (mounted) setState(() => _loading = false);
    }
  }

  @override
  void reloadData() => _load();
  @override
  Map<String, Map<String, String>> getConfigData() => {
    'mount': {'enable': _enable ? '1' : '0', 'delay': _delay.toString()},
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
          section: 'mount',
          field: 'enable',
          label: 'Enable Mount Emulation',
          value: _enable,
          onChanged: (v) => setState(() => _enable = v),
          searchKeyword: kw,
        ),
        SettingField(
          projectPath: widget.projectPath,
          section: 'mount',
          field: 'delay',
          label: 'Delay',
          searchKeyword: kw,
          child: SizedBox(
            width: 160,
            child: NumberBox<int>(
              value: _delay,
              onChanged: (v) {
                if (v != null) setState(() => _delay = v);
              },
              min: 0,
              max: 60,
              mode: SpinButtonPlacementMode.inline,
            ),
          ),
        ),
      ],
    );
  }
}

class VideoSection extends StatefulWidget {
  final String projectPath;
  final String searchKeyword;
  const VideoSection({
    super.key,
    required this.projectPath,
    this.searchKeyword = '',
  });
  @override
  State<VideoSection> createState() => _VideoSectionState();
}

class _VideoSectionState extends _EnableSectionState<VideoSection> {
  @override
  String get sectionName => 'video';
  @override
  String get enableLabel => 'Enable Video Output';
  @override
  String get projectPath => widget.projectPath;
  @override
  String get searchKeyword => widget.searchKeyword;
  @override
  void initState() {
    super.initState();
    load();
  }
}

class ButtonsSection extends StatefulWidget {
  final String projectPath;
  final String searchKeyword;
  const ButtonsSection({
    super.key,
    required this.projectPath,
    this.searchKeyword = '',
  });
  @override
  State<ButtonsSection> createState() => _ButtonsSectionState();
}

class _ButtonsSectionState extends State<ButtonsSection>
    implements ConfigSection {
  bool _loading = true;
  final Map<String, TextEditingController> _keyCtrl = {};
  @override
  void initState() {
    super.initState();
    for (int i = 1; i <= 5; i++) {
      _keyCtrl['key$i'] = TextEditingController();
    }
    _load();
  }

  @override
  void dispose() {
    for (final c in _keyCtrl.values) {
      c.dispose();
    }
    super.dispose();
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    try {
      final s = (await IniReader.load(widget.projectPath))?.section('buttons');
      if (s != null) {
        for (final e in _keyCtrl.entries) {
          final v = s.getString(e.key);
          if (v.isNotEmpty) e.value.text = v;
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
    'buttons': _keyCtrl.map((k, v) => MapEntry(k, v.text)),
  };
  @override
  Widget build(BuildContext context) {
    if (_loading) return const SizedBox.shrink();
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        for (int i = 1; i <= 5; i++)
          VkKeyRow(label: 'KEY $i', controller: _keyCtrl['key$i']!),
      ],
    );
  }
}
