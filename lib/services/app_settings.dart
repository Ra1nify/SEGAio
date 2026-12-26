import 'dart:convert';
import 'dart:io';

import 'package:fluent_ui/fluent_ui.dart';
import 'package:flutter_acrylic/flutter_acrylic.dart' as flutter_acrylic;

import '../shared/app_paths.dart';

/// Unified persistence for settings.json.
///
/// All keys live in one file and are written via merge (read-modify-write)
/// so callers updating a subset of keys cannot drop keys owned elsewhere:
/// - [themeMode] / [windowEffect] / [locale]: owned by main.dart
/// - [segatoolsVersion] / [segatoolsTag]: owned by SegatoolsUpdater
/// - [silentLaunch] / [autoRevealer]: global launch behaviour defaults
/// Unknown keys (e.g. chuniioRsVersion) present in the file are preserved.
class AppSettings {
  ThemeMode themeMode;
  flutter_acrylic.WindowEffect windowEffect;
  Locale locale;
  String? segatoolsVersion;

  /// Gitea release tag（键 'segatoolsTag'），与 [segatoolsVersion] 同风格：
  /// 非 null 时 save 才写回该键，null 时不写（保留文件中既有值）。
  String? segatoolsTag;
  bool silentLaunch;
  bool autoRevealer;

  /// Raw map captured by [load]; merged (under the fresh file contents)
  /// on [save] so unknown keys loaded earlier are never dropped.
  final Map<String, dynamic> _rawData;

  AppSettings({
    this.themeMode = ThemeMode.system,
    this.windowEffect = flutter_acrylic.WindowEffect.mica,
    this.locale = const Locale('zh'),
    this.segatoolsVersion,
    this.segatoolsTag,
    this.silentLaunch = false,
    this.autoRevealer = false,
    Map<String, dynamic> rawData = const {},
  }) : _rawData = rawData;

  /// 进程内缓存：[load] 命中后不再读盘，[save] 成功后刷新为本次保存的
  /// 实例（main.dart 先 load 再改字段存回、或新构造实例后 save 均成立）。
  /// 文件被外部修改时需调用 [invalidateCache] 强制重读。
  static AppSettings? _cache;

  static void invalidateCache() {
    _cache = null;
  }

  /// Loads the full settings (defaults: system / mica / zh).
  /// 命中内存缓存时直接返回缓存实例，不读盘。
  static Future<AppSettings> load() async {
    final cached = _cache;
    if (cached != null) return cached;
    final loaded = await _loadFromDisk();
    _cache = loaded;
    return loaded;
  }

  static Future<AppSettings> _loadFromDisk() async {
    try {
      final file = File(await AppPaths.settingsFile);
      if (await file.exists()) {
        final data =
            jsonDecode(await file.readAsString()) as Map<String, dynamic>;
        final themeMode = ThemeMode.values.firstWhere(
          (e) => e.toString() == 'ThemeMode.${data['themeMode']}',
          orElse: () => ThemeMode.system,
        );
        final effect = flutter_acrylic.WindowEffect.values.firstWhere(
          (e) => e.name == data['windowEffect'],
          orElse: () => flutter_acrylic.WindowEffect.mica,
        );
        Locale? locale;
        final langStr = data['language'] as String?;
        if (langStr != null) {
          final parts = langStr.split('_');
          locale = Locale(parts.first, parts.length > 1 ? parts.last : null);
        }
        return AppSettings(
          themeMode: themeMode,
          windowEffect: effect,
          locale: locale ?? const Locale('zh'),
          segatoolsVersion: data['segatoolsVersion'] as String?,
          segatoolsTag: data['segatoolsTag'] as String?,
          silentLaunch: data['silentLaunch'] == true,
          autoRevealer: data['autoRevealer'] == true,
          rawData: Map<String, dynamic>.from(data),
        );
      }
    } catch (_) {}
    return AppSettings();
  }

  /// Merges this instance's values into settings.json and writes all keys.
  ///
  /// Existing keys in the file are preserved (the map captured by [load]
  /// is retained in [_rawData] and merged under the fresh file contents,
  /// so unknown keys such as chuniioRsVersion survive a save); a null
  /// [segatoolsVersion] leaves the stored value untouched (use
  /// [setSegatoolsVersion] to set or clear that key explicitly).
  Future<void> save() async {
    try {
      final file = File(await AppPaths.settingsFile);
      final data = <String, dynamic>{..._rawData, ...await _readMap(file)};
      data['themeMode'] = themeMode.name;
      data['windowEffect'] = windowEffect.name;
      data['language'] = _localeToString(locale);
      data['silentLaunch'] = silentLaunch;
      data['autoRevealer'] = autoRevealer;
      if (segatoolsVersion != null) {
        data['segatoolsVersion'] = segatoolsVersion;
      }
      if (segatoolsTag != null) {
        data['segatoolsTag'] = segatoolsTag;
      }
      await file.writeAsString(jsonEncode(data));
      _cache = this;
    } catch (_) {}
  }

  /// Updates only the segatoolsVersion key, preserving all other keys.
  /// Pass null to remove the key.
  static Future<void> setSegatoolsVersion(String? version) async {
    try {
      final file = File(await AppPaths.settingsFile);
      final data = await _readMap(file);
      if (version != null) {
        data['segatoolsVersion'] = version;
      } else {
        data.remove('segatoolsVersion');
      }
      await file.writeAsString(jsonEncode(data));
      // 缓存实例同步，避免随后的 load() 读到旧 segatoolsVersion。
      _cache?.segatoolsVersion = version;
    } catch (_) {}
  }

  /// Convenience reader for the stored segatools version.
  static Future<String?> savedSegatoolsVersion() async {
    return (await load()).segatoolsVersion;
  }

  static Future<Map<String, dynamic>> _readMap(File file) async {
    try {
      if (await file.exists()) {
        return jsonDecode(await file.readAsString()) as Map<String, dynamic>;
      }
    } catch (_) {}
    return {};
  }

  static String _localeToString(Locale locale) {
    return locale.countryCode != null
        ? '${locale.languageCode}_${locale.countryCode}'
        : locale.languageCode;
  }
}
