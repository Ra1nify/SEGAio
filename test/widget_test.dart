import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:flutter_acrylic/flutter_acrylic.dart' as flutter_acrylic;

import 'package:segaio/main.dart';

void main() {
  testWidgets('App can be instantiated', (WidgetTester tester) async {
    // 默认测试窗口 800x600 过小，Settings 页的 ComboBox 会溢出；
    // 使用接近真实桌面窗口的尺寸。
    tester.view.physicalSize = const Size(1600, 1000);
    tester.view.devicePixelRatio = 1.0;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);

    await tester.pumpWidget(const MyApp(
      initialThemeMode: ThemeMode.system,
      initialWindowEffect: flutter_acrylic.WindowEffect.mica,
      initialLocale: Locale('zh'),
    ));
    await tester.pumpAndSettle();
  });
}
