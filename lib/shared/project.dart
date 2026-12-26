class Project {
  final String id;
  final String name;
  final String path;
  final String type;
  final String createdAt;
  int sortIndex;
  final int errState;
  bool isGlobalRelative;
  bool? silentLaunchOverride;
  bool? autoRevealerOverride;

  Project({
    required this.id,
    required this.name,
    required this.path,
    required this.type,
    required this.createdAt,
    required this.sortIndex,
    required this.errState,
    this.isGlobalRelative = false,
    this.silentLaunchOverride,
    this.autoRevealerOverride,
  });

  static bool? _overrideFromJson(dynamic v) =>
      v == 1 ? true : v == 0 ? false : null;

  factory Project.fromJson(Map<String, dynamic> json) => Project(
    id: json['id'] ?? '',
    name: json['name'] ?? '',
    path: json['path'] ?? '',
    type: json['variety'] ?? '',
    createdAt: json['create_at'] ?? '',
    sortIndex: json['sort_index'] ?? 0,
    errState: json['err_state'] ?? 0,
    isGlobalRelative: (json['is_global_relative'] ?? 0) == 1,
    silentLaunchOverride: _overrideFromJson(json['silent_launch']),
    autoRevealerOverride: _overrideFromJson(json['auto_revealer']),
  );

  Map<String, dynamic> toJson() => {
    'id': id,
    'name': name,
    'path': path,
    'variety': type,
    'create_at': createdAt,
    'sort_index': sortIndex,
    'err_state': errState,
    'is_global_relative': isGlobalRelative ? 1 : 0,
    'silent_launch': silentLaunchOverride == null ? -1 : (silentLaunchOverride! ? 1 : 0),
    'auto_revealer': autoRevealerOverride == null ? -1 : (autoRevealerOverride! ? 1 : 0),
  };

  bool effectiveSilentLaunch(bool global) => silentLaunchOverride ?? global;
  bool effectiveAutoRevealer(bool global) => autoRevealerOverride ?? global;
}