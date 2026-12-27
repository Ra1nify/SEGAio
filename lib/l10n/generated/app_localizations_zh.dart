// ignore: unused_import
import 'package:intl/intl.dart' as intl;
import 'app_localizations.dart';

// ignore_for_file: type=lint

/// The translations for Chinese (`zh`).
class AppLocalizationsZh extends AppLocalizations {
  AppLocalizationsZh([String locale = 'zh']) : super(locale);

  @override
  String get themeMode => '主题模式';

  @override
  String get systemMode => '跟随系统';

  @override
  String get lightMode => '浅色模式';

  @override
  String get darkMode => '深色模式';

  @override
  String get createConfig => '创建配置';

  @override
  String get manageConfig => '管理配置';

  @override
  String get noConfigFound => '未发现配置文件';

  @override
  String get settings => '设置';

  @override
  String get appearance => '外观设置';

  @override
  String get language => '语言';

  @override
  String get about => '关于项目';

  @override
  String get projectDescription => '一款基于 Dniel97-segatools 的 SEGA 相关 I/O 工具';

  @override
  String get version => '版本';

  @override
  String get githubRepo => 'GitHub 仓库';

  @override
  String get githubSub => '查看源代码或提交 Issue';

  @override
  String get overview => '总览';

  @override
  String get dataManagement => '数据管理';

  @override
  String get configFolder => '配置文件存储位置';

  @override
  String get configFolderDesc => '所有的项目列表和配置记录均保存在 %AppData%/SEGAIO 中';

  @override
  String get openFolder => '打开文件夹';

  @override
  String get launcher => '启动器';

  @override
  String get revealer => 'Revealer';

  @override
  String get windowMaterial => '窗口材质';

  @override
  String get materialAcrylic => '亚克力';

  @override
  String get materialMica => '云母';

  @override
  String get materialTabbed => '云母 Alt / Tabbed';

  @override
  String get dataStorage => '数据存储';

  @override
  String get dataStorageDesc => '应用运行数据、配置缓存及 segatools 存档';

  @override
  String get segatoolsVersionTitle => 'segatools版本';

  @override
  String get noData => '无数据';

  @override
  String get onlineUpdate => '在线更新';

  @override
  String get localUpdate => '本地更新';

  @override
  String get reset => '重置';

  @override
  String get launchBehavior => '启动行为';

  @override
  String get silentLaunch => '静默启动';

  @override
  String get autoRevealer => '伴随启动 Revealer';

  @override
  String get launchConfirmTitle => '启动确认';

  @override
  String get launchConfirmBat => '启动脚本';

  @override
  String get launchConfirmRevealer =>
      '自动启动 Revealer（立即开始读取，检测到输入数据后切换到 Revealer 页）';

  @override
  String get launchConfirmSilent => '静默启动（以后不再弹出此确认）';

  @override
  String get revealerMatchFailed =>
      '无法从 IO DLL 文件名匹配 Revealer 类型，本次不启动 Revealer';

  @override
  String get launchCancelled => '已取消';

  @override
  String get collapseSidebar => '收起侧边栏';

  @override
  String get expandSidebar => '展开侧边栏';
}

/// The translations for Chinese, as used in Taiwan (`zh_TW`).
class AppLocalizationsZhTw extends AppLocalizationsZh {
  AppLocalizationsZhTw() : super('zh_TW');

  @override
  String get themeMode => '主題模式';

  @override
  String get systemMode => '跟隨系統';

  @override
  String get lightMode => '淺色模式';

  @override
  String get darkMode => '深色模式';

  @override
  String get createConfig => '建立配置';

  @override
  String get manageConfig => '管理配置';

  @override
  String get noConfigFound => '未發現設定檔';

  @override
  String get settings => '設定';

  @override
  String get appearance => '外觀設定';

  @override
  String get language => '語言';

  @override
  String get about => '關於專案';

  @override
  String get projectDescription => '一款基於 Dniel97-segatools 的 SEGA 相關 I/O 工具';

  @override
  String get version => '版本';

  @override
  String get githubRepo => 'GitHub 儲存庫';

  @override
  String get githubSub => '查看原始碼或提交 Issue';

  @override
  String get overview => '總覽';

  @override
  String get dataManagement => '數據管理';

  @override
  String get configFolder => '配置檔案存儲位置';

  @override
  String get configFolderDesc => '所有的項目列表和配置記錄均保存在 %AppData%/SEGAIO 中';

  @override
  String get openFolder => '打開資料夾';

  @override
  String get launcher => '啟動器';

  @override
  String get revealer => 'Revealer';

  @override
  String get windowMaterial => '視窗材質';

  @override
  String get materialAcrylic => '亞克力';

  @override
  String get materialMica => '雲母';

  @override
  String get materialTabbed => '雲母 Alt / Tabbed';

  @override
  String get dataStorage => '數據儲存';

  @override
  String get dataStorageDesc => '應用程式運行數據、配置快取及 segatools 存檔';

  @override
  String get segatoolsVersionTitle => 'segatools版本';

  @override
  String get noData => '無資料';

  @override
  String get onlineUpdate => '線上更新';

  @override
  String get localUpdate => '本機更新';

  @override
  String get reset => '重置';

  @override
  String get launchBehavior => '啟動行為';

  @override
  String get silentLaunch => '靜默啟動';

  @override
  String get autoRevealer => '伴隨啟動 Revealer';

  @override
  String get launchConfirmTitle => '啟動確認';

  @override
  String get launchConfirmBat => '啟動腳本';

  @override
  String get launchConfirmRevealer =>
      '自動啟動 Revealer（立即開始讀取，偵測到輸入資料後切換到 Revealer 頁）';

  @override
  String get launchConfirmSilent => '靜默啟動（以後不再彈出此確認）';

  @override
  String get revealerMatchFailed =>
      '無法從 IO DLL 檔案名匹配 Revealer 類型，本次不啟動 Revealer';

  @override
  String get launchCancelled => '已取消';

  @override
  String get collapseSidebar => '收合側邊欄';

  @override
  String get expandSidebar => '展開側邊欄';
}
