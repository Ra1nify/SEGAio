import 'package:flutter/foundation.dart';

import 'database.dart';
import 'project.dart';

/// 进程内单例项目仓库：页面通过 [projects] 读取、通过 add/removeById/
/// replaceAll/save 修改，变更经 [JsonDbService] 落盘并 notifyListeners。
class ProjectStore extends ChangeNotifier {
  ProjectStore._();

  static final ProjectStore instance = ProjectStore._();

  List<Project> _projects = [];

  List<Project> get projects => List.unmodifiable(_projects);

  bool _loaded = false;
  bool get isLoaded => _loaded;

  Future<void> load() async {
    if (_loaded) return;
    _projects = await JsonDbService.loadProjects();
    _loaded = true;
    notifyListeners();
  }

  Future<void> add(Project p) async {
    _projects = [..._projects, p];
    await _persist();
  }

  Future<void> removeById(String id) async {
    _projects = _projects.where((e) => e.id != id).toList();
    await _persist();
  }

  Future<void> replaceAll(List<Project> ps) async {
    _projects = List.of(ps);
    await _persist();
  }

  /// 项目对象已就地修改后调用，重新落盘并通知监听者。
  Future<void> save() async {
    await _persist();
  }

  Future<void> _persist() async {
    // saveProjects 会就地 sort 传入列表，传副本避免外部引用被排序意外影响。
    await JsonDbService.saveProjects(List.of(_projects));
    notifyListeners();
  }
}
