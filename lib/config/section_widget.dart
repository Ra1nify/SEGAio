import 'package:fluent_ui/fluent_ui.dart';
import '../shared/vk.dart';

/// 每个 INI section 的抽象接口
/// 所有 section widget 的 state 都应混入此类
abstract class ConfigSection {
  /// 返回 section 名称 → { key → value } 的映射用于写入 INI
  Map<String, Map<String, String>> getConfigData();

  /// 强制重新加载 INI 数据
  void reloadData();
}

/// 可复用的虚拟键编辑行：只读 TextBox + 键名徽章 + 键盘扫描按钮
class VkKeyRow extends StatelessWidget {
  final String label;
  final TextEditingController controller;
  final String? tooltip;

  const VkKeyRow({
    super.key,
    required this.label,
    required this.controller,
    this.tooltip,
  });

  @override
  Widget build(BuildContext context) {
    final t = FluentTheme.of(context);
    final name = VKMapper.parse(controller.text);
    final keyLabel = tooltip == null ? label : null;

    final labelWidget = keyLabel != null
        ? Text(keyLabel)
        : Tooltip(message: tooltip!, child: Text(label));

    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 4),
      child: Row(
        children: [
          Expanded(flex: 3, child: labelWidget),
          Expanded(flex: 7, child: Row(children: [
            Expanded(child: TextBox(controller: controller, readOnly: true)),
            const SizedBox(width: 8),
            Container(
              width: 80,
              alignment: Alignment.center,
              padding: const EdgeInsets.symmetric(vertical: 6),
              decoration: BoxDecoration(
                border: Border.all(color: t.resources.surfaceStrokeColorDefault),
                borderRadius: BorderRadius.circular(4),
              ),
              child: Text(name,
                  style: TextStyle(color: t.accentColor, fontWeight: FontWeight.bold)),
            ),
            const SizedBox(width: 8),
            Button(
              child: const Icon(FluentIcons.keyboard_classic),
              onPressed: () => VKMapper.scan(context, (hex) => controller.text = hex),
            ),
          ])),
        ],
      ),
    );
  }
}
