import 'package:fluent_ui/fluent_ui.dart';

class TtydPage extends StatelessWidget {
  final List<String> lines;

  const TtydPage({super.key, this.lines = const []});

  static List<String> _mockLines() => List.generate(64, (i) {
    final addr    = (i * 16).toRadixString(16).padLeft(4, '0').toUpperCase();
    final hexLine = List.filled(16, '00').join(' ');
    return '$addr | $hexLine';
  });

  @override
  Widget build(BuildContext context) {
    final theme = FluentTheme.of(context);
    final res   = theme.resources;

    final display = lines.isEmpty ? _mockLines() : lines;
    final content = display.join('\n');

    return Column(
      children: [
        Container(
          padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 6),
          decoration: BoxDecoration(
            border: Border(
              bottom: BorderSide(
                color: res.dividerStrokeColorDefault,
              ),
            ),
          ),
          child: Row(
            children: [
              Icon(
                FluentIcons.command_prompt,
                size:  10,
                color: res.textFillColorPrimary,
              ),
              const SizedBox(width: 10),
              Text(
                'DEBUG TERMINAL – HEX MIRROR',
                style: TextStyle(
                  fontSize:      11,
                  fontWeight:    FontWeight.w600,
                  color:         res.textFillColorPrimary,
                  letterSpacing: 0.5,
                  fontFamily:    'Segoe UI',
                ),
              ),
              const Spacer(),
              Text(
                'LINES: ${display.length}',
                style: TextStyle(
                  fontSize:   11,
                  color:      res.textFillColorSecondary,
                  fontFamily: 'Consolas',
                ),
              ),
            ],
          ),
        ),

        Expanded(
          child: SingleChildScrollView(
            padding:  const EdgeInsets.all(16),
            physics:  const BouncingScrollPhysics(),
            child: SelectableText(
              content,
              style: TextStyle(
                color:         res.textFillColorPrimary,
                fontFamily:    'Consolas',
                fontSize:      12,
                height:        1.5,
                letterSpacing: 1.0,
                fontWeight:    FontWeight.w400,
              ),
            ),
          ),
        ),
      ],
    );
  }
}