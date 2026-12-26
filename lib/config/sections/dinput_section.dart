import 'package:fluent_ui/fluent_ui.dart';
import '../../shared/ini_reader.dart';
import '../section_widget.dart';
import '../setting_field.dart';

/// [dinput] — DirectInput 方向盘/手柄绑定，字段集随游戏类型变化：
/// 通用:       deviceName + 按钮号行 + 力反馈参数
/// +轴/踏板:   idac / idz / swdc (pedalsName / brakeAxis / accelAxis / reverse*)
/// +换挡/档位: idac / idz (shifterName / shiftDn / shiftUp / gear1-6)
/// +拨片/彩灯: swdc (paddleLeft/paddleRight / wheelRed/Blue/Yellow/Green)
/// apm3:       home + button1-8（无轴/踏板/力反馈）
class DinputSection extends StatefulWidget {
  final String projectPath;
  final String searchKeyword;
  final String gameType;
  const DinputSection({
    super.key,
    required this.projectPath,
    this.searchKeyword = '',
    this.gameType = '',
  });
  @override
  State<DinputSection> createState() => _DinputSectionState();
}

class _DinputSectionState extends State<DinputSection>
    implements ConfigSection {
  bool _loading = true;
  final _devCtrl = TextEditingController();
  final _pedalsCtrl = TextEditingController();
  final _shifterCtrl = TextEditingController();
  final _brakeCtrl = TextEditingController(text: 'RZ');
  final _accelCtrl = TextEditingController(text: 'Y');
  final Map<String, int> _btns = {};
  bool _reverseAccel = false, _reverseBrake = false;
  int _constFF = 100,
      _damper = 100,
      _rumble = 100,
      _rumbleDur = 1000,
      _baseDamper = 20,
      _deadband = 20;
  final _axes = ['X', 'Y', 'Z', 'RX', 'RY', 'RZ', 'U', 'V'];

  bool get _showAxes => widget.gameType != 'apm3';
  bool get _showShifter =>
      widget.gameType == 'idac' || widget.gameType == 'idz';
  bool get _showPaddles => widget.gameType == 'swdc';
  bool get _showWheels => widget.gameType == 'swdc';
  bool get _showFf => widget.gameType != 'apm3';
  bool get _isApm3 => widget.gameType == 'apm3';

  /// 数字按钮行（DirectInput 按钮从 1 开始编号）
  List<String> get _btnFields {
    final l = <String>['start', 'viewChg'];
    if (_showShifter || _showPaddles || _showWheels) {
      l.addAll(['left', 'right', 'up', 'down']);
    }
    if (_showShifter) {
      l.addAll(['shiftDn', 'shiftUp']);
      for (int i = 1; i <= 6; i++) {
        l.add('gear$i');
      }
    }
    if (_showPaddles) l.addAll(['paddleLeft', 'paddleRight']);
    if (_showWheels) {
      l.addAll(['wheelRed', 'wheelBlue', 'wheelYellow', 'wheelGreen']);
    }
    if (_isApm3) {
      l.add('home');
      for (int i = 1; i <= 8; i++) {
        l.add('button$i');
      }
    }
    return l;
  }

  static const _btnDefaults = {
    'start': 1,
    'viewChg': 2,
    'left': 7,
    'right': 8,
    'up': 4,
    'down': 3,
    'shiftDn': 6,
    'shiftUp': 5,
    'gear1': 13,
    'gear2': 14,
    'gear3': 15,
    'gear4': 16,
    'gear5': 17,
    'gear6': 18,
    'paddleLeft': 6,
    'paddleRight': 5,
    'wheelRed': 7,
    'wheelBlue': 8,
    'wheelYellow': 9,
    'wheelGreen': 10,
    'home': 10,
    'button1': 1,
    'button2': 4,
    'button3': 6,
    'button4': 5,
    'button5': 2,
    'button6': 3,
    'button7': 8,
    'button8': 7,
  };

  @override
  void initState() {
    super.initState();
    for (final f in _btnFields) {
      _btns[f] = _btnDefaults[f] ?? 0;
    }
    _load();
  }

  @override
  void dispose() {
    _devCtrl.dispose();
    _pedalsCtrl.dispose();
    _shifterCtrl.dispose();
    _brakeCtrl.dispose();
    _accelCtrl.dispose();
    super.dispose();
  }

  Future<void> _load() async {
    setState(() => _loading = true);
    try {
      final s = (await IniReader.load(widget.projectPath))?.section('dinput');
      if (s != null) {
        _devCtrl.text = s.getString('deviceName');
        _pedalsCtrl.text = s.getString('pedalsName');
        _shifterCtrl.text = s.getString('shifterName');
        _brakeCtrl.text = s.getString('brakeAxis', 'RZ');
        _accelCtrl.text = s.getString('accelAxis', 'Y');
        for (final f in _btnFields) {
          _btns[f] = s.getInt(f, _btnDefaults[f] ?? 0);
        }
        _reverseAccel = s.getString('reverseAccelAxis') == '1';
        _reverseBrake = s.getString('reverseBrakeAxis') == '1';
        _constFF = s.getInt('constantForceStrength', 100);
        _damper = s.getInt('damperStrength', 100);
        _rumble = s.getInt('rumbleStrength', 100);
        _rumbleDur = s.getInt('rumbleDuration', 1000);
        _baseDamper = s.getInt('baseDamperFraction', 20);
        _deadband = s.getInt('deadband', 20);
      }
    } finally {
      if (mounted) setState(() => _loading = false);
    }
  }

  @override
  void reloadData() => _load();

  @override
  Map<String, Map<String, String>> getConfigData() {
    final m = <String, String>{'deviceName': _devCtrl.text};
    if (_showAxes) {
      m['pedalsName'] = _pedalsCtrl.text;
      m['brakeAxis'] = _brakeCtrl.text;
      m['accelAxis'] = _accelCtrl.text;
    }
    if (_showShifter) m['shifterName'] = _shifterCtrl.text;
    for (final e in _btns.entries) {
      m[e.key] = e.value.toString();
    }
    if (_showAxes) {
      m['reverseAccelAxis'] = _reverseAccel ? '1' : '0';
      m['reverseBrakeAxis'] = _reverseBrake ? '1' : '0';
    }
    if (_showFf) {
      m['constantForceStrength'] = _constFF.toString();
      m['damperStrength'] = _damper.toString();
      m['rumbleStrength'] = _rumble.toString();
      m['rumbleDuration'] = _rumbleDur.toString();
      m['baseDamperFraction'] = _baseDamper.toString();
      m['deadband'] = _deadband.toString();
    }
    return {'dinput': m};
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
          section: 'dinput',
          field: 'deviceName',
          label: 'Wheel Device Name',
          searchKeyword: kw,
          child: TextBox(controller: _devCtrl, placeholder: 'e.g. G29'),
        ),
        if (_showAxes) ...[
          SettingField(
            projectPath: widget.projectPath,
            section: 'dinput',
            field: 'pedalsName',
            label: 'Pedals Device Name',
            searchKeyword: kw,
            child: TextBox(
              controller: _pedalsCtrl,
              placeholder: 'Leave blank if combined',
            ),
          ),
          SettingField(
            projectPath: widget.projectPath,
            section: 'dinput',
            field: 'brakeAxis',
            label: 'Brake Axis',
            searchKeyword: kw,
            child: ComboBox<String>(
              value: _brakeCtrl.text,
              items: _axes
                  .map((e) => ComboBoxItem(value: e, child: Text(e)))
                  .toList(),
              onChanged: (v) => setState(() => _brakeCtrl.text = v!),
            ),
          ),
          SettingField(
            projectPath: widget.projectPath,
            section: 'dinput',
            field: 'accelAxis',
            label: 'Accel Axis',
            searchKeyword: kw,
            child: ComboBox<String>(
              value: _accelCtrl.text,
              items: _axes
                  .map((e) => ComboBoxItem(value: e, child: Text(e)))
                  .toList(),
              onChanged: (v) => setState(() => _accelCtrl.text = v!),
            ),
          ),
        ],
        if (_showShifter)
          SettingField(
            projectPath: widget.projectPath,
            section: 'dinput',
            field: 'shifterName',
            label: 'Shifter Device Name',
            searchKeyword: kw,
            child: TextBox(
              controller: _shifterCtrl,
              placeholder: 'Leave blank to simulate',
            ),
          ),
        const Divider(),
        const Padding(
          padding: EdgeInsets.only(bottom: 4),
          child: Text(
            'Button Mappings',
            style: TextStyle(fontWeight: FontWeight.w600),
          ),
        ),
        for (final f in _btnFields)
          _nb(f, _labelOf(f), _btns[f]!, (v) => _btns[f] = v),
        if (_showAxes) ...[
          SwitchField(
            projectPath: widget.projectPath,
            section: 'dinput',
            field: 'reverseAccelAxis',
            label: 'Reverse Accel Axis',
            value: _reverseAccel,
            onChanged: (v) => setState(() => _reverseAccel = v),
            searchKeyword: kw,
          ),
          SwitchField(
            projectPath: widget.projectPath,
            section: 'dinput',
            field: 'reverseBrakeAxis',
            label: 'Reverse Brake Axis',
            value: _reverseBrake,
            onChanged: (v) => setState(() => _reverseBrake = v),
            searchKeyword: kw,
          ),
        ],
        if (_showFf) ...[
          const Divider(),
          const Padding(
            padding: EdgeInsets.only(bottom: 4),
            child: Text(
              'Force Feedback',
              style: TextStyle(fontWeight: FontWeight.w600),
            ),
          ),
          _nb(
            'constantForceStrength',
            'Constant Force %',
            _constFF,
            (v) => _constFF = v,
          ),
          _nb('damperStrength', 'Damper %', _damper, (v) => _damper = v),
          _nb('rumbleStrength', 'Rumble %', _rumble, (v) => _rumble = v),
          _nb(
            'rumbleDuration',
            'Rumble Duration Factor',
            _rumbleDur,
            (v) => _rumbleDur = v,
          ),
          _nb(
            'baseDamperFraction',
            'Base Damper',
            _baseDamper,
            (v) => _baseDamper = v,
          ),
          _nb('deadband', 'Deadband (x0.1%)', _deadband, (v) => _deadband = v),
        ],
      ],
    );
  }

  String _labelOf(String f) {
    const map = {
      'start': 'Start Button',
      'viewChg': 'View Change',
      'left': 'Left',
      'right': 'Right',
      'up': 'Up',
      'down': 'Down',
      'shiftDn': 'Shift Down',
      'shiftUp': 'Shift Up',
      'gear1': 'Gear 1',
      'gear2': 'Gear 2',
      'gear3': 'Gear 3',
      'gear4': 'Gear 4',
      'gear5': 'Gear 5',
      'gear6': 'Gear 6',
      'paddleLeft': 'Paddle Left',
      'paddleRight': 'Paddle Right',
      'wheelRed': 'Wheel Red',
      'wheelBlue': 'Wheel Blue',
      'wheelYellow': 'Wheel Yellow',
      'wheelGreen': 'Wheel Green',
      'home': 'Home Button',
      'button1': 'Button 1',
      'button2': 'Button 2',
      'button3': 'Button 3',
      'button4': 'Button 4',
      'button5': 'Button 5',
      'button6': 'Button 6',
      'button7': 'Button 7',
      'button8': 'Button 8',
    };
    return map[f] ?? f;
  }

  Widget _nb(String field, String label, int val, ValueChanged<int> onChanged) {
    return SettingField(
      projectPath: widget.projectPath,
      section: 'dinput',
      field: field,
      label: label,
      searchKeyword: widget.searchKeyword,
      child: SizedBox(
        width: 120,
        child: NumberBox<int>(
          value: val,
          onChanged: (v) {
            if (v != null) setState(() => onChanged(v));
          },
          min: 0,
          max: 32767,
          mode: SpinButtonPlacementMode.inline,
        ),
      ),
    );
  }
}
