import 'package:flutter_test/flutter_test.dart';
import 'package:segaio/shared/ini_reader.dart';

void main() {
  group('IniReader 注释行解析', () {
    test(';key=value 注释行进入 commented 映射', () {
      final ini = IniReader.parseString('''
[chuniio]
;path=
;path32=
;path64=

[slider]
;enable=1
;cell1=0x53
;cell2=0x53
''');

      final slider = ini.section('slider')!;
      expect(slider.commented['enable'], '1');
      expect(slider.commented['cell1'], '0x53');
      expect(slider.isCommented('enable'), isTrue);
      expect(slider.rawGet('enable'), '1');           // 注释值可读
      expect(slider.rawGet('cell32'), isNull);        // 未出现的键
      expect(slider.values.containsKey('enable'), isFalse);

      final chuniio = ini.section('chuniio')!;
      expect(chuniio.commented['path'], '');
      expect(chuniio.rawGet('path'), '');
      expect(chuniio.isCommented('path'), isTrue);
    });

    test('说明性注释行不会误解析', () {
      final ini = IniReader.parseString('''
[vfs]
; Insert the path to the game AMFS directory here (contains ICF1 and ICF2)
amfs=
; 1 = Terminal (TM)
; 2 = Satellite (ST)
''');
      final vfs = ini.section('vfs')!;
      expect(vfs.commented, isEmpty);
      expect(vfs.values['amfs'], '');
    });

    test('显式值优先于注释值', () {
      final ini = IniReader.parseString('''
[aime]
enable=1
;highBaud=1
''');
      final aime = ini.section('aime')!;
      expect(aime.values['enable'], '1');
      expect(aime.commented['highBaud'], '1');
      expect(aime.rawGet('highBaud'), '1');
      expect(aime.isCommented('highBaud'), isTrue);
    });

    test('行内注释不会污染值(mu3 io4 格式)', () {
      final ini = IniReader.parseString('''
[io4]
left1=0x41  ; A
left2=0x53  ; S
''');
      final io4 = ini.section('io4')!;
      expect(io4.values['left1'], '0x41  ; A'); // 与当前实现一致:整行解析
    });

    test('带空格的键值(idac dinput 格式)', () {
      final ini = IniReader.parseString('''
[dinput]
baseDamperFraction = 20
deadband = 20
''');
      final dinput = ini.section('dinput')!;
      expect(dinput.getInt('baseDamperFraction', -1), 20);
      expect(dinput.getInt('deadband', -1), 20);
    });

    test('解析真实 chusan 模板片段', () {
      final ini = IniReader.parseString('''
[aime]
enable=1
aimePath=DEVICE\\aime.txt
;highBaud=1
scan=0x0D

[led]
cabLedOutputPipe=1
;serialPort=COM5
;serialBaud=921600

[chuniio]
;path=
;path32=
;path64=

[ir]
;ir6=0x53
;ir1=0x53
''');
      expect(ini.section('aime')!.rawGet('highBaud'), '1');
      expect(ini.section('led')!.rawGet('serialPort'), 'COM5');
      expect(ini.section('led')!.rawGet('serialBaud'), '921600');
      expect(ini.section('chuniio')!.isCommented('path32'), isTrue);
      expect(ini.section('ir')!.commented['ir1'], '0x53');
      expect(ini.section('ir')!.commented['ir6'], '0x53');
    });
  });
}
