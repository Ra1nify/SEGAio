import 'dart:typed_data';

import 'package:flutter_test/flutter_test.dart';
import 'package:segaio/revealer/inject.dart';

void main() {
  group('ChusanGoInject (34-byte Rust serialize protocol)', () {
    test('decodes flags/air/slider from a known sample', () {
      // [0] flags: bit0 test=1, bit1 service=0
      // [1] air byte: bits 0, 2, 5 set -> air = [1,0,1,0,0,1]
      // [2..34] slider: 1..32
      final raw = Uint8List.fromList([
        0x01,
        0x25, // 0b00100101
        for (var i = 1; i <= 32; i++) i,
      ]);
      expect(raw.length, ChusanGoInject.kSize);

      final data = ChusanGoInject(raw).inject();
      expect(data.test, isTrue);
      expect(data.service, isFalse);
      expect(data.air, [1, 0, 1, 0, 0, 1]);
      expect(data.slider, List.generate(32, (i) => i + 1));
    });

    test('service bit and zero input', () {
      final raw = Uint8List(ChusanGoInject.kSize)..[0] = 0x02;
      final data = ChusanGoInject(raw).inject();
      expect(data.test, isFalse);
      expect(data.service, isTrue);
      expect(data.air, List.filled(6, 0));
      expect(data.slider, List.filled(32, 0));

      final short = ChusanGoInject(Uint8List(10)).inject();
      expect(short.test, isFalse);
      expect(short.service, isFalse);
      expect(short.slider, List.filled(32, 0));
    });
  });

  group('Mu3GoInject (4-byte protocol)', () {
    test('decodes LE int16 stick and LE uint16 button mask', () {
      // stick = -1234 (0xFB2E), buttons mask = 0x0105 (bits 0, 2, 8)
      final raw = Uint8List.fromList([0x2E, 0xFB, 0x05, 0x01]);
      final data = Mu3GoInject(raw).inject();
      expect(data.stick, -1234);
      expect(data.buttons.length, 9);
      expect(data.buttons, [
        true, false, true, false, false, false, false, false, true,
      ]);
    });
  });

  group('Mai2GoInject (5-byte protocol)', () {
    test('decodes five bitmap bytes', () {
      final raw = Uint8List.fromList([0x01, 0x02, 0x03, 0x80, 0xFF]);
      final data = Mai2GoInject(raw).inject();
      expect(data.a, [true, false, false, false, false, false, false, false]);
      expect(data.b, [false, true, false, false, false, false, false, false]);
      expect(data.c, [true, true]);
      expect(data.d, [false, false, false, false, false, false, false, true]);
      expect(data.e, List.filled(8, true));
    });
  });
}
