import 'dart:typed_data';

import 'package:fluent_ui/fluent_ui.dart';

import '../inject.dart';

// Brand active-state colors retained from the Material original (blue
// square buttons, red L/R rect buttons). Each is defined once here
// instead of scattering Material accent literals.
const _kButtonActiveColor = Color(0xFF448AFF); // Material blue accent
const _kRectButtonActiveColor = Color(0xFFFF5252); // Material red accent

class Mu3Page extends StatelessWidget {
  final Uint8List? rawData;
  const Mu3Page({super.key, this.rawData});

  @override
  Widget build(BuildContext context) {
    final data = Mu3GoInject(
      rawData ?? Uint8List(Mu3GoInject.kSize),
    ).inject();

    return Column(
      children: [
        Padding(
          padding: const EdgeInsets.fromLTRB(16, 16, 16, 0),
          child: SizedBox(
            height: 100,
            child: Row(
              children: [
                const _SideButtons(),
                const Expanded(child: SizedBox()),
                const _AccessCodePanel(),
              ],
            ),
          ),
        ),
        const SizedBox(height: 32),
        Expanded(
          child: Padding(
            padding: const EdgeInsets.symmetric(horizontal: 40),
            child: Column(
              children: [
                _StickBar(value: data.stick),
                const Spacer(flex: 1),
                _ButtonLayout(buttons: data.buttons),
                const Spacer(flex: 2),
              ],
            ),
          ),
        ),
      ],
    );
  }
}

class _SideButtons extends StatelessWidget {
  const _SideButtons();

  @override
  Widget build(BuildContext context) {
    const labels   = ['COIN', 'SERV', 'TEST', 'CODE'];
    final res = FluentTheme.of(context).resources;
    final baseColor = res.subtleFillColorSecondary;

    return SizedBox(
      width: 70,
      child: Column(
        children: labels.map((l) {
          return Expanded(
            child: Container(
              margin: const EdgeInsets.symmetric(vertical: 2),
              decoration: BoxDecoration(
                color:        baseColor,
                borderRadius: BorderRadius.circular(4),
                border:       Border.all(
                  color: res.cardStrokeColorDefault,
                ),
              ),
              child: Center(
                child: Text(
                  l,
                  style: TextStyle(
                    fontSize:   11,
                    fontWeight: FontWeight.bold,
                    color: res.textFillColorSecondary,
                  ),
                ),
              ),
            ),
          );
        }).toList(),
      ),
    );
  }
}


class _AccessCodePanel extends StatelessWidget {
  const _AccessCodePanel();

  @override
  Widget build(BuildContext context) {
    final theme = FluentTheme.of(context);
    final res = theme.resources;
    return Container(
      width: 100,
      decoration: BoxDecoration(
        color: res.cardBackgroundFillColorDefault,
        borderRadius: BorderRadius.circular(8),
        border: Border.all(color: res.cardStrokeColorDefault),
      ),
      child: Column(
        mainAxisAlignment: MainAxisAlignment.center,
        children: [
          Text(
            'ACCESS CODE',
            style: TextStyle(
              fontSize: 11,
              color: theme.accentColor.normal,
              fontWeight: FontWeight.bold,
            ),
          ),
          const SizedBox(height: 8),
          Text(
            '00000\n00000\n00000\n00000',
            textAlign: TextAlign.center,
            style: TextStyle(
              fontSize:   12,
              fontFamily: 'monospace',
              color:  res.textFillColorSecondary,
              height: 1.2,
            ),
          ),
        ],
      ),
    );
  }
}

class _StickBar extends StatelessWidget {
  final int  value;
  const _StickBar({required this.value});

  @override
  Widget build(BuildContext context) {
    final res = FluentTheme.of(context).resources;
    return Container(
      width:  double.infinity,
      height: 40,
      decoration: BoxDecoration(
        color: res.subtleFillColorSecondary,
        borderRadius: BorderRadius.circular(4),
        border: Border.all(color: res.cardStrokeColorDefault),
      ),
      child: Center(
        child: Text(
          'STICK / MENU 0 : $value',
          style: TextStyle(
            fontSize:      13,
            fontFamily:    'Consolas',
            fontWeight:    FontWeight.bold,
            letterSpacing: 1.5,
            color: res.textFillColorSecondary,
          ),
        ),
      ),
    );
  }
}


class _ButtonLayout extends StatelessWidget {
  final List<bool> buttons;
  const _ButtonLayout({required this.buttons});

  @override
  Widget build(BuildContext context) {
    return Row(
      mainAxisAlignment: MainAxisAlignment.center,
      children: [
        _RectButton(label: 'L', active: buttons[0]),
        const SizedBox(width: 40),
        Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Row(
              children: [
                _SqButton(label: '7', active: buttons[7]),
                const SizedBox(width: 140),
                _SqButton(label: '8', active: buttons[8]),
              ],
            ),
            const SizedBox(height: 16),
            Row(
              children: List.generate(
                6,
                    (i) => _SqButton(
                  label:  '${i + 1}',
                  active: buttons[i + 1],
                ),
              ),
            ),
          ],
        ),
        const SizedBox(width: 40),
        _RectButton(label: 'R', active: buttons[6]),
      ],
    );
  }
}

class _SqButton extends StatelessWidget {
  final String label;
  final bool   active;
  const _SqButton({
    required this.label,
    required this.active,
  });

  @override
  Widget build(BuildContext context) {
    final res = FluentTheme.of(context).resources;
    return Container(
      width:  75,
      height: 75,
      margin: const EdgeInsets.all(4),
      decoration: BoxDecoration(
        color: active
            ? _kButtonActiveColor
            : res.subtleFillColorSecondary,
        borderRadius: BorderRadius.circular(8),
        border: Border.all(color: res.cardStrokeColorDefault),
      ),
      child: Center(
        child: Text(
          label,
          style: TextStyle(
            fontSize:   22,
            fontWeight: FontWeight.bold,
            color: res.textFillColorSecondary,
          ),
        ),
      ),
    );
  }
}

class _RectButton extends StatelessWidget {
  final String label;
  final bool   active;
  const _RectButton({
    required this.label,
    required this.active,
  });

  @override
  Widget build(BuildContext context) {
    final res = FluentTheme.of(context).resources;
    return Container(
      width:  75,
      height: 170,
      decoration: BoxDecoration(
        color: active
            ? _kRectButtonActiveColor.withValues(alpha: 0.7)
            : res.cardBackgroundFillColorDefault,
        borderRadius: BorderRadius.circular(12),
        border: Border.all(
          color: res.cardStrokeColorDefault,
          width: 2,
        ),
      ),
      child: Center(
        child: Text(
          label,
          style: TextStyle(
            fontSize:   32,
            fontWeight: FontWeight.w900,
            color: res.textFillColorSecondary,
          ),
        ),
      ),
    );
  }
}
