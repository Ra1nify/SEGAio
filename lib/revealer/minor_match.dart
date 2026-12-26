import '../shared/ini_reader.dart';
import '../shared/project.dart';

class MinorMatch {
  final String variety;
  final String family;
  final String minor;

  const MinorMatch(this.variety, this.family, this.minor);
}

class MinorMatcher {
  static const Map<String, String> _familyOf = {
    'chusan': 'Chusan',
    'chuni': 'Chusan',
    'mu3': 'Mu3',
    'mai2': 'Mai2',
  };

  static const Map<String, String> _sectionOf = {
    'chusan': 'chuniio',
    'chuni': 'chuniio',
    'mu3': 'mu3io',
    'mai2': 'mai2io',
  };

  static Future<MinorMatch?> matchForProject(Project project) async {
    final variety = project.type.trim().toLowerCase();
    final family = _familyOf[variety];
    final sectionName = _sectionOf[variety];
    if (family == null || sectionName == null) return null;

    final ini = await IniReader.load(project.path);
    final section = ini?.section(sectionName);
    if (section == null) return null;

    String? candidate;
    for (final key in const ['path64', 'path32', 'path']) {
      final value = _valueFor(section, key);
      if (value != null && value.trim().isNotEmpty) {
        candidate = value.trim();
        break;
      }
    }
    if (candidate == null) return null;

    var raw = candidate.trim();
    if (raw.length >= 2 && raw.startsWith('"') && raw.endsWith('"')) {
      raw = raw.substring(1, raw.length - 1);
    }
    final base = raw.replaceAll('\\', '/').split('/').last.toLowerCase();
    if (base.isEmpty) return null;

    final minor = _matchMinor(base, variety);
    if (minor == null) return null;
    return MinorMatch(variety, family, minor);
  }

  static String? _valueFor(IniSection section, String key) {
    final direct = section.values[key];
    if (direct != null) return direct;
    for (final entry in section.values.entries) {
      if (entry.key.toLowerCase() == key.toLowerCase()) return entry.value;
    }
    return null;
  }

  static String? _matchMinor(String base, String variety) {
    if (base.contains('rustnithm')) return 'Rustnithm';
    if (base.contains('laverita_v2')) return 'LaveritaV2';
    if (base.contains('laverita')) {
      return variety == 'chuni' ? 'LaveritaV2' : 'LaveritaV3';
    }
    if (base.contains('tasoller_plus') || base.contains('tasollerplus')) {
      return 'TasollerPlus';
    }
    if (base.contains('tasoller_v1')) return 'TasollerV1';
    if (base.contains('tasoller_v2')) return 'TasollerV2';
    if (base.contains('tasoller')) return 'TasollerV2';
    if (base.contains('yubideck')) return 'Yubideck';
    if (base.contains('yuangeki')) return 'Yuangeki';
    // maitroller before ontroller so it is never swallowed by a later check.
    if (base.contains('maitroller')) return 'Maitroller';
    if (base.contains('ontroller')) return 'Ontroller';
    if (base.contains('adx')) return 'ADX';
    if (base.contains('ndx')) return 'NDX';
    return null;
  }
}
