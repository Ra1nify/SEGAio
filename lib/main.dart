import 'dart:async';

import 'package:fluent_ui/fluent_ui.dart';
import 'package:flutter_acrylic/flutter_acrylic.dart' as flutter_acrylic;
import 'package:window_manager/window_manager.dart';
import 'package:flutter/foundation.dart';

import 'pages/launcher.dart';
import 'pages/settings.dart';
import 'pages/config.dart';
import 'revealer/init.dart';
import 'revealer/inject.dart';
import 'services/app_settings.dart';
import 'services/segatools_updater.dart';
import 'services/chuniio_rs_updater.dart';
import 'shared/project_store.dart';
import 'l10n/generated/app_localizations.dart';

/// 自定义滚动行为 — 禁用所有滚动条渲染
class _NoScrollbarBehavior extends FluentScrollBehavior {
  const _NoScrollbarBehavior();
  @override
  Widget buildScrollbar(
    BuildContext context,
    Widget child,
    ScrollableDetails details,
  ) => child;
}

void main() async {
  WidgetsFlutterBinding.ensureInitialized();
  await flutter_acrylic.Window.initialize();
  await windowManager.ensureInitialized();
  await windowManager.setMinimumSize(const Size(720, 480));

  final saved = await AppSettings.load();
  final themeMode = saved.themeMode;
  final windowEffect = saved.windowEffect;
  final locale = saved.locale;
  final isDark = themeMode == ThemeMode.system
      ? PlatformDispatcher.instance.platformBrightness == Brightness.dark
      : themeMode == ThemeMode.dark;

  windowManager.waitUntilReadyToShow().then((_) async {
    await windowManager.setSize(const Size(1180, 760));
    await windowManager.setBackgroundColor(Colors.transparent);
    await windowManager.show();
    await flutter_acrylic.Window.setEffect(effect: windowEffect, dark: isDark);
  });

  runApp(
    MyApp(
      initialThemeMode: themeMode,
      initialWindowEffect: windowEffect,
      initialLocale: locale,
    ),
  );
}

// 品牌强调色：刻意偏离系统强调色的唯一单点定义（WinUI 规范允许页面/应用级偏离，
// 但必须单点收拢，不得在各处散列硬编码）。
const Color _fluentAccent = Color(0xFF0078D4);

FluentThemeData _buildTheme(Brightness brightness) {
  return FluentThemeData(
    brightness: brightness,
    accentColor: _fluentAccent.toAccentColor(),
    scaffoldBackgroundColor: Colors.transparent,
    navigationPaneTheme: NavigationPaneThemeData(
      backgroundColor: Colors.transparent,
    ),
  );
}

class MyApp extends StatefulWidget {
  final ThemeMode initialThemeMode;
  final flutter_acrylic.WindowEffect initialWindowEffect;
  final Locale initialLocale;
  const MyApp({
    super.key,
    required this.initialThemeMode,
    required this.initialWindowEffect,
    required this.initialLocale,
  });
  @override
  State<MyApp> createState() => _MyAppState();
}

class _MyAppState extends State<MyApp> {
  late Locale _locale;
  late ThemeMode _themeMode;
  late flutter_acrylic.WindowEffect _windowEffect;

  @override
  void initState() {
    super.initState();
    _locale = widget.initialLocale;
    _themeMode = widget.initialThemeMode;
    _windowEffect = widget.initialWindowEffect;
  }

  // 先 load 再改字段存回，避免裸 AppSettings() 把 silentLaunch /
  // autoRevealer 等未由本页持有的键以默认值覆盖。
  Future<void> _saveSettings() async {
    final s = await AppSettings.load();
    s.themeMode = _themeMode;
    s.windowEffect = _windowEffect;
    s.locale = _locale;
    await s.save();
  }

  void setLocale(Locale locale) async {
    setState(() => _locale = locale);
    await _saveSettings();
  }

  void setThemeMode(ThemeMode mode) async {
    setState(() => _themeMode = mode);
    await _applyWindowEffect();
    await _saveSettings();
  }

  void setWindowEffect(flutter_acrylic.WindowEffect effect) async {
    setState(() => _windowEffect = effect);
    await _applyWindowEffect();
    await _saveSettings();
  }

  Future<void> _applyWindowEffect() async {
    final isDark =
        _themeMode == ThemeMode.dark ||
        (_themeMode == ThemeMode.system &&
            PlatformDispatcher.instance.platformBrightness == Brightness.dark);
    await flutter_acrylic.Window.setEffect(effect: _windowEffect, dark: isDark);
  }

  @override
  Widget build(BuildContext context) {
    return FluentApp(
      debugShowCheckedModeBanner: false,
      locale: _locale,
      localizationsDelegates: AppLocalizations.localizationsDelegates,
      supportedLocales: AppLocalizations.supportedLocales,
      themeMode: _themeMode,
      theme: _buildTheme(Brightness.light),
      darkTheme: _buildTheme(Brightness.dark),
      scrollBehavior: const _NoScrollbarBehavior(),
      home: MainNavigation(
        onLocaleChange: setLocale,
        currentThemeMode: _themeMode,
        onThemeModeChange: setThemeMode,
        currentWindowEffect: _windowEffect,
        onWindowEffectChange: setWindowEffect,
      ),
    );
  }
}

class MainNavigation extends StatefulWidget {
  final Function(Locale) onLocaleChange;
  final ThemeMode currentThemeMode;
  final Function(ThemeMode) onThemeModeChange;
  final flutter_acrylic.WindowEffect currentWindowEffect;
  final Function(flutter_acrylic.WindowEffect) onWindowEffectChange;

  const MainNavigation({
    super.key,
    required this.onLocaleChange,
    required this.currentThemeMode,
    required this.onThemeModeChange,
    required this.currentWindowEffect,
    required this.onWindowEffectChange,
  });

  @override
  State<MainNavigation> createState() => _MainNavigationState();
}

class _MainNavigationState extends State<MainNavigation> {
  // 默认打开设置页（NavigationPane 计数含 footer，3=Settings 页）
  int _currentIndex = 3;

  // 自维护侧边栏展开态：fluent_ui 内置 toggle 在 expanded/auto 模式下
  // 直接 return（toggleCompactOpenMode 仅 compact 生效），宽窗口下按了无反应。
  bool _paneExpanded = true;

  void _navigateTo(int index) {
    setState(() => _currentIndex = index);
  }

  void _togglePane() {
    setState(() => _paneExpanded = !_paneExpanded);
  }

  @override
  Widget build(BuildContext context) {
    final loc = AppLocalizations.of(context)!;

    return Column(
      children: [
        Expanded(
          child: NavigationView(
            pane: NavigationPane(
              selected: _currentIndex,
              onChanged: _navigateTo,
              displayMode: _paneExpanded
                  ? PaneDisplayMode.expanded
                  : PaneDisplayMode.compact,
              toggleable: false,
              header: Align(
                alignment: _paneExpanded
                    ? Alignment.centerRight
                    : Alignment.center,
                child: Tooltip(
                  message: _paneExpanded
                      ? loc.collapseSidebar
                      : loc.expandSidebar,
                  child: IconButton(
                    icon: Icon(
                      _paneExpanded
                          ? FluentIcons.chevron_left
                          : FluentIcons.chevron_right,
                      size: 14,
                    ),
                    onPressed: _togglePane,
                  ),
                ),
              ),
              size: const NavigationPaneSize(
                openMaxWidth: 150,
                openMinWidth: 50,
              ),
              items: [
                PaneItem(
                  icon: const Icon(FluentIcons.home),
                  title: Text(loc.launcher),
                  body: LauncherPage(onNavigate: (i) => _navigateTo(i)),
                ),
                PaneItem(
                  key: const ValueKey('config'),
                  icon: const Icon(FluentIcons.page_list),
                  title: Text(loc.manageConfig),
                  body: ConfigPage(title: loc.manageConfig),
                ),
                PaneItem(
                  key: const ValueKey('revealer'),
                  icon: const Icon(FluentIcons.view_all),
                  title: Text(loc.revealer),
                  body: const RevealerPage(),
                ),
              ],
              footerItems: [
                PaneItem(
                  icon: const Icon(FluentIcons.settings),
                  title: Text(loc.settings),
                  body: SettingsPage(
                    currentThemeMode: widget.currentThemeMode,
                    onThemeModeChange: widget.onThemeModeChange,
                    onLocaleChange: widget.onLocaleChange,
                    currentWindowEffect: widget.currentWindowEffect,
                    onWindowEffectChange: widget.onWindowEffectChange,
                  ),
                ),
                PaneItemSeparator(),
              ],
            ),
          ),
        ),
        _StatusBar(
          onGoSegatools: () => _navigateTo(3),
          onGoConfig: () => _navigateTo(1),
        ),
      ],
    );
  }
}

/// 底部状态栏：segatools / chuniio-rs 版本（含新版提示）、项目数、Revealer 状态。
class _StatusBar extends StatefulWidget {
  final VoidCallback onGoSegatools;
  final VoidCallback onGoConfig;

  const _StatusBar({required this.onGoSegatools, required this.onGoConfig});

  @override
  State<_StatusBar> createState() => _StatusBarState();
}

class _StatusBarState extends State<_StatusBar> {
  final ProjectStore _store = ProjectStore.instance;
  String? _segatoolsVersion;
  String? _segatoolsTag;
  bool _segatoolsHasUpdate = false;
  String? _chuniioVersion;
  bool _chuniioHasUpdate = false;
  bool _revealerRunning = false;
  Timer? _revealerTimer;

  @override
  void initState() {
    super.initState();
    _store.addListener(_onStoreChanged);
    _store.load();
    _revealerRunning = GoRevealerBridge.instance.isRunning;
    _revealerTimer = Timer.periodic(const Duration(seconds: 1), (_) {
      final running = GoRevealerBridge.instance.isRunning;
      if (running != _revealerRunning && mounted) {
        setState(() => _revealerRunning = running);
      }
    });
    _loadVersions();
  }

  @override
  void dispose() {
    _store.removeListener(_onStoreChanged);
    _revealerTimer?.cancel();
    super.dispose();
  }

  void _onStoreChanged() {
    if (!mounted) return;
    setState(() {});
  }

  Future<void> _loadVersions() async {
    final settings = await AppSettings.load();
    if (!mounted) return;
    setState(() {
      _segatoolsVersion = settings.segatoolsVersion;
      _segatoolsTag = settings.segatoolsTag;
    });

    // segatools 新版检查：已存 tag 为 null 时不显示新版。
    try {
      final latest = await SegatoolsUpdater.fetchLatestTag();
      if (!mounted) return;
      if (latest != null && _segatoolsTag != null && latest != _segatoolsTag) {
        setState(() => _segatoolsHasUpdate = true);
      }
    } catch (_) {}

    // chuniio-rs：已存版本兜底 + 更新检查。
    try {
      final saved = await ChuniioRsUpdater.savedVersion();
      if (!mounted) return;
      setState(() => _chuniioVersion = saved);
      final result = await ChuniioRsUpdater.checkUpdate();
      if (!mounted) return;
      setState(() {
        _chuniioVersion = result.current ?? saved;
        _chuniioHasUpdate = result.hasUpdate;
      });
    } catch (_) {
      try {
        final saved = await ChuniioRsUpdater.savedVersion();
        if (mounted) setState(() => _chuniioVersion = saved);
      } catch (_) {}
    }
  }

  @override
  Widget build(BuildContext context) {
    final theme = FluentTheme.of(context);
    final caption = theme.typography.caption;
    final borderColor = (caption?.color ?? Colors.grey).withValues(alpha: 0.25);
    final segatoolsText = 'segatools: ${_segatoolsVersion ?? '未下载'}';
    final chuniioText =
        'chuniio-rs: ${_chuniioVersion ?? '未下载'}${_chuniioHasUpdate ? ' ·有新版' : ''}';

    return Container(
      height: 28,
      alignment: Alignment.centerLeft,
      padding: const EdgeInsets.symmetric(horizontal: 12),
      decoration: BoxDecoration(
        color: theme.cardColor,
        border: Border(top: BorderSide(color: borderColor)),
      ),
      child: Row(
        children: [
          GestureDetector(
            behavior: HitTestBehavior.opaque,
            onTap: widget.onGoSegatools,
            child: Row(
              mainAxisSize: MainAxisSize.min,
              children: [
                Text(segatoolsText, style: caption),
                if (_segatoolsHasUpdate)
                  Text(' ·有新版', style: caption?.copyWith(color: Colors.orange)),
              ],
            ),
          ),
          const SizedBox(width: 16),
          GestureDetector(
            behavior: HitTestBehavior.opaque,
            onTap: widget.onGoConfig,
            child: Text(
              chuniioText,
              style: caption?.copyWith(
                color: _chuniioHasUpdate ? Colors.red : caption.color,
              ),
            ),
          ),
          const Spacer(),
          Text('项目: ${_store.projects.length}', style: caption),
          const SizedBox(width: 16),
          Text('Revealer: ${_revealerRunning ? '读取中' : '已停止'}', style: caption),
        ],
      ),
    );
  }
}
