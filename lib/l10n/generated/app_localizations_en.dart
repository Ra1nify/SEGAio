// ignore: unused_import
import 'package:intl/intl.dart' as intl;
import 'app_localizations.dart';

// ignore_for_file: type=lint

/// The translations for English (`en`).
class AppLocalizationsEn extends AppLocalizations {
  AppLocalizationsEn([String locale = 'en']) : super(locale);

  @override
  String get themeMode => 'Theme Mode';

  @override
  String get systemMode => 'Follow System';

  @override
  String get lightMode => 'Light Mode';

  @override
  String get darkMode => 'Dark Mode';

  @override
  String get createConfig => 'Create Config';

  @override
  String get manageConfig => 'Manage Config';

  @override
  String get noConfigFound => 'No configuration found';

  @override
  String get settings => 'Settings';

  @override
  String get appearance => 'Appearance';

  @override
  String get language => 'Language';

  @override
  String get about => 'About Project';

  @override
  String get projectDescription =>
      'Tools for SEGA-related I/O, based on Dniel97-segatools';

  @override
  String get version => 'Version';

  @override
  String get githubRepo => 'GitHub Repository';

  @override
  String get githubSub => 'View source code or submit issues';

  @override
  String get overview => 'Overview';

  @override
  String get dataManagement => 'Data Management';

  @override
  String get configFolder => 'Config Storage Location';

  @override
  String get configFolderDesc =>
      'Project lists and logs are saved in %AppData%/SEGAIO';

  @override
  String get openFolder => 'Open Folder';

  @override
  String get launcher => 'Launcher';

  @override
  String get revealer => 'Revealer';

  @override
  String get windowMaterial => 'Window Material';

  @override
  String get materialAcrylic => 'Acrylic';

  @override
  String get materialMica => 'Mica';

  @override
  String get materialTabbed => 'Mica Alt / Tabbed';

  @override
  String get dataStorage => 'Data Storage';

  @override
  String get dataStorageDesc =>
      'Application runtime data, config cache, and segatools saves';

  @override
  String get segatoolsVersionTitle => 'segatools Version';

  @override
  String get noData => 'No Data';

  @override
  String get onlineUpdate => 'Online Update';

  @override
  String get localUpdate => 'Local Update';

  @override
  String get reset => 'Reset';

  @override
  String get launchBehavior => 'Launch Behavior';

  @override
  String get silentLaunch => 'Silent Launch';

  @override
  String get autoRevealer => 'Launch Revealer Alongside';

  @override
  String get launchConfirmTitle => 'Launch Confirmation';

  @override
  String get launchConfirmBat => 'Launch Script';

  @override
  String get launchConfirmRevealer =>
      'Auto-start Revealer (starts reading immediately and switches to the Revealer page when input data arrives)';

  @override
  String get launchConfirmSilent =>
      'Silent launch (don\'t show this confirmation again)';

  @override
  String get revealerMatchFailed =>
      'Could not match Revealer type from IO DLL file name; Revealer will not be started this time';

  @override
  String get launchCancelled => 'Cancelled';

  @override
  String get collapseSidebar => 'Collapse sidebar';

  @override
  String get expandSidebar => 'Expand sidebar';
}
