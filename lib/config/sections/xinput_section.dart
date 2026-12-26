import 'package:fluent_ui/fluent_ui.dart';
import '../../shared/ini_reader.dart';
import '../section_widget.dart';
import '../setting_field.dart';

class XinputSection extends StatefulWidget {
  final String projectPath;
  final String searchKeyword;
  final String gameType;
  const XinputSection({
    super.key,
    required this.projectPath,
    this.searchKeyword = '',
    this.gameType = '',
  });
  @override
  State<XinputSection> createState() => _XinputSectionState();
}

class _XinputSectionState extends State<XinputSection>
    implements ConfigSection {
  bool _loading = true,
      _autoN = true,
      _singleStick = true,
      _linear = true,
      _analogStick = true;
  int _leftDead = 7849, _rightDead = 8689, _stickDeadzone = 7849;

  bool get _showAnalogStick =>
      widget.gameType == 'apm3'; // apm3 有 analogStickEnabled
  bool get _showStickDeadzone =>
      widget.gameType == 'fgo'; // fgo 有 stickDeadzone

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    try {
      final s = (await IniReader.load(widget.projectPath))?.section('xinput');
      if (s != null) {
        _autoN = s.rawGetOrDefault('autoNeutral', '1') == '1';
        _singleStick = s.rawGetOrDefault('singleStickSteering', '1') == '1';
        _linear = s.rawGetOrDefault('linearSteering', '1') == '1';
        _leftDead = s.getInt('leftStickDeadzone', 7849);
        _rightDead = s.getInt('rightStickDeadzone', 8689);
        _analogStick = s.rawGetOrDefault('analogStickEnabled', '1') == '1';
        _stickDeadzone = s.getInt('stickDeadzone', 7849);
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
      'autoNeutral': _autoN ? '1' : '0',
      'singleStickSteering': _singleStick ? '1' : '0',
      'linearSteering': _linear ? '1' : '0',
      'leftStickDeadzone': _leftDead.toString(),
      'rightStickDeadzone': _rightDead.toString(),
    };
    if (_showAnalogStick) m['analogStickEnabled'] = _analogStick ? '1' : '0';
    if (_showStickDeadzone) m['stickDeadzone'] = _stickDeadzone.toString();
    return {'xinput': m};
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
          section: 'xinput',
          field: 'autoNeutral',
          label: 'Auto Neutral',
          value: _autoN,
          onChanged: (v) => setState(() => _autoN = v),
          searchKeyword: kw,
        ),
        SwitchField(
          projectPath: widget.projectPath,
          section: 'xinput',
          field: 'singleStickSteering',
          label: 'Single Stick Steering',
          value: _singleStick,
          onChanged: (v) => setState(() => _singleStick = v),
          searchKeyword: kw,
        ),
        SwitchField(
          projectPath: widget.projectPath,
          section: 'xinput',
          field: 'linearSteering',
          label: 'Linear Steering',
          value: _linear,
          onChanged: (v) => setState(() => _linear = v),
          searchKeyword: kw,
        ),
        SettingField(
          projectPath: widget.projectPath,
          section: 'xinput',
          field: 'leftStickDeadzone',
          label: 'Left Stick Deadzone',
          searchKeyword: kw,
          child: NumberBox<int>(
            value: _leftDead,
            onChanged: (v) {
              if (v != null) setState(() => _leftDead = v);
            },
            min: 0,
            max: 32767,
            mode: SpinButtonPlacementMode.inline,
          ),
        ),
        SettingField(
          projectPath: widget.projectPath,
          section: 'xinput',
          field: 'rightStickDeadzone',
          label: 'Right Stick Deadzone',
          searchKeyword: kw,
          child: NumberBox<int>(
            value: _rightDead,
            onChanged: (v) {
              if (v != null) setState(() => _rightDead = v);
            },
            min: 0,
            max: 32767,
            mode: SpinButtonPlacementMode.inline,
          ),
        ),
        if (_showAnalogStick)
          SwitchField(
            projectPath: widget.projectPath,
            section: 'xinput',
            field: 'analogStickEnabled',
            label: 'Analog Stick Enabled',
            value: _analogStick,
            onChanged: (v) => setState(() => _analogStick = v),
            searchKeyword: kw,
          ),
        if (_showStickDeadzone)
          SettingField(
            projectPath: widget.projectPath,
            section: 'xinput',
            field: 'stickDeadzone',
            label: 'Stick Deadzone',
            searchKeyword: kw,
            child: NumberBox<int>(
              value: _stickDeadzone,
              onChanged: (v) {
                if (v != null) setState(() => _stickDeadzone = v);
              },
              min: 0,
              max: 32767,
              mode: SpinButtonPlacementMode.inline,
            ),
          ),
      ],
    );
  }
}
