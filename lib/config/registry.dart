import 'package:fluent_ui/fluent_ui.dart';

/// 一个 INI section 的定义
class SectionDef {
  final String name; // INI section 名称
  final IconData icon;
  final String label;

  const SectionDef({
    required this.name,
    required this.icon,
    required this.label,
  });

  /// 以 ini 风格显示的标题: [vfs]
  String get displayLabel => '[$name]';
}

/// 一条启动命令
class LaunchCmd {
  final String exe; // 可执行文件，如 "inject_x64.exe" / "inject.exe"
  final List<String> args; // 参数列表
  final bool waitExit; // 是否等待此进程退出（主游戏=true，后台 daemon=false）
  final bool background; // 是否后台启动（对应 start /min）

  const LaunchCmd({
    required this.exe,
    required this.args,
    this.waitExit = false,
    this.background = false,
  });
}

/// 游戏类型定义
class GameType {
  final String id;
  final String label;
  final String detectFile;
  final List<LaunchCmd> launchCmds;
  final List<String> serverProcessNames; // 需要 kill 的后台进程

  /// 主游戏进程名（不含 .exe，如 chusanApp / sinmai / APMV3System），
  /// 用于 Launcher 轮询判断游戏是否在运行。
  final String gameProcess;
  final List<SectionDef> sections;

  GameType({
    required this.id,
    required this.label,
    required this.detectFile,
    required this.gameProcess,
    this.launchCmds = const [],
    this.serverProcessNames = const [],
    required this.sections,
  });
}

// ─── 全部 section 定义（名称与 segatools.ini 一一对应） ───

// 通用
const _vfs = SectionDef(
  name: 'vfs',
  icon: FluentIcons.folder_open,
  label: '[vfs]',
);
const _aime = SectionDef(
  name: 'aime',
  icon: FluentIcons.business_card,
  label: '[aime]',
);
const _aime2 = SectionDef(
  name: 'aime2',
  icon: FluentIcons.business_card,
  label: '[aime2]',
);
const _aimeio = SectionDef(
  name: 'aimeio',
  icon: FluentIcons.game,
  label: '[aimeio]',
);
const _dns = SectionDef(
  name: 'dns',
  icon: FluentIcons.network_tower,
  label: '[dns]',
);
const _netenv = SectionDef(
  name: 'netenv',
  icon: FluentIcons.network_tower,
  label: '[netenv]',
);
const _keychip = SectionDef(
  name: 'keychip',
  icon: FluentIcons.settings,
  label: '[keychip]',
);
const _pcbid = SectionDef(
  name: 'pcbid',
  icon: FluentIcons.settings,
  label: '[pcbid]',
);
const _system = SectionDef(
  name: 'system',
  icon: FluentIcons.settings,
  label: '[system]',
);
const _gfx = SectionDef(name: 'gfx', icon: FluentIcons.video, label: '[gfx]');
const _vfd = SectionDef(name: 'vfd', icon: FluentIcons.video, label: '[vfd]');
const _video = SectionDef(
  name: 'video',
  icon: FluentIcons.video,
  label: '[video]',
);

// LED
const _led = SectionDef(
  name: 'led',
  icon: FluentIcons.lightbulb,
  label: '[led]',
);
const _led15070 = SectionDef(
  name: 'led15070',
  icon: FluentIcons.lightbulb,
  label: '[led15070]',
);
const _led15093 = SectionDef(
  name: 'led15093',
  icon: FluentIcons.lightbulb,
  label: '[led15093]',
);

// 输入
const _io3 = SectionDef(
  name: 'io3',
  icon: FluentIcons.button_control,
  label: '[io3]',
);
const _io4 = SectionDef(
  name: 'io4',
  icon: FluentIcons.button_control,
  label: '[io4]',
);
const _keyboard = SectionDef(
  name: 'keyboard',
  icon: FluentIcons.keyboard_classic,
  label: '[keyboard]',
);
const _xinput = SectionDef(
  name: 'xinput',
  icon: FluentIcons.game,
  label: '[xinput]',
);
const _dinput = SectionDef(
  name: 'dinput',
  icon: FluentIcons.game,
  label: '[dinput]',
);
const _button = SectionDef(
  name: 'button',
  icon: FluentIcons.button_control,
  label: '[button]',
);
const _touch = SectionDef(
  name: 'touch',
  icon: FluentIcons.touch,
  label: '[touch]',
);
const _slider = SectionDef(
  name: 'slider',
  icon: FluentIcons.touch,
  label: '[slider]',
);
const _ir = SectionDef(name: 'ir', icon: FluentIcons.hands_free, label: '[ir]');
const _buttons = SectionDef(
  name: 'buttons',
  icon: FluentIcons.button_control,
  label: '[buttons]',
);
const _revio = SectionDef(
  name: 'revio',
  icon: FluentIcons.button_control,
  label: '[revio]',
);
const _zinput = SectionDef(
  name: 'zinput',
  icon: FluentIcons.button_control,
  label: '[zinput]',
);

// 功能
const _gpio = SectionDef(
  name: 'gpio',
  icon: FluentIcons.switch_widget,
  label: '[gpio]',
);
const _printer = SectionDef(
  name: 'printer',
  icon: FluentIcons.print,
  label: '[printer]',
);
const _unity = SectionDef(
  name: 'unity',
  icon: FluentIcons.code,
  label: '[unity]',
);
const _eeprom = SectionDef(
  name: 'eeprom',
  icon: FluentIcons.save,
  label: '[eeprom]',
);
const _sram = SectionDef(name: 'sram', icon: FluentIcons.save, label: '[sram]');
const _ffb = SectionDef(
  name: 'ffb',
  icon: FluentIcons.radio_bullet,
  label: '[ffb]',
);
const _indrun = SectionDef(
  name: 'indrun',
  icon: FluentIcons.code,
  label: '[indrun]',
);
const _mount = SectionDef(
  name: 'mount',
  icon: FluentIcons.folder_open,
  label: '[mount]',
);
const _ds = SectionDef(name: 'ds', icon: FluentIcons.settings, label: '[ds]');
const _deckReader = SectionDef(
  name: 'deckReader',
  icon: FluentIcons.business_card,
  label: '[deckReader]',
);
const _flatPanelReader = SectionDef(
  name: 'flatPanelReader',
  icon: FluentIcons.business_card,
  label: '[flatPanelReader]',
);
const _ftdi = SectionDef(name: 'ftdi', icon: FluentIcons.usb, label: '[ftdi]');
const _elizabeth = SectionDef(
  name: 'elizabeth',
  icon: FluentIcons.game,
  label: '[elizabeth]',
);
const _y3ws = SectionDef(
  name: 'y3ws',
  icon: FluentIcons.network_tower,
  label: '[y3ws]',
);
const _gun = SectionDef(name: 'gun', icon: FluentIcons.game, label: '[gun]');

// 各游戏专属 IO DLL
const _apm3io = SectionDef(
  name: 'apm3io',
  icon: FluentIcons.game,
  label: '[apm3io]',
);
const _chuniio = SectionDef(
  name: 'chuniio',
  icon: FluentIcons.game,
  label: '[chuniio]',
);
const _cxbio = SectionDef(
  name: 'cxbio',
  icon: FluentIcons.game,
  label: '[cxbio]',
);
const _divaio = SectionDef(
  name: 'divaio',
  icon: FluentIcons.game,
  label: '[divaio]',
);
const _ektio = SectionDef(
  name: 'ektio',
  icon: FluentIcons.game,
  label: '[ektio]',
);
const _fgoio = SectionDef(
  name: 'fgoio',
  icon: FluentIcons.game,
  label: '[fgoio]',
);
const _idacio = SectionDef(
  name: 'idacio',
  icon: FluentIcons.game,
  label: '[idacio]',
);
const _idzio = SectionDef(
  name: 'idzio',
  icon: FluentIcons.game,
  label: '[idzio]',
);
const _kemonoio = SectionDef(
  name: 'kemonoio',
  icon: FluentIcons.game,
  label: '[kemonoio]',
);
const _mai2io = SectionDef(
  name: 'mai2io',
  icon: FluentIcons.game,
  label: '[mai2io]',
);
const _mercuryio = SectionDef(
  name: 'mercuryio',
  icon: FluentIcons.game,
  label: '[mercuryio]',
);
const _mu3io = SectionDef(
  name: 'mu3io',
  icon: FluentIcons.game,
  label: '[mu3io]',
);
const _sekitoio = SectionDef(
  name: 'sekitoio',
  icon: FluentIcons.game,
  label: '[sekitoio]',
);
const _swdcio = SectionDef(
  name: 'swdcio',
  icon: FluentIcons.game,
  label: '[swdcio]',
);
const _tokyoio = SectionDef(
  name: 'tokyoio',
  icon: FluentIcons.game,
  label: '[tokyoio]',
);
const _y3io = SectionDef(name: 'y3io', icon: FluentIcons.game, label: '[y3io]');
const _hodzeroio = SectionDef(
  name: 'hodzeroio',
  icon: FluentIcons.game,
  label: '[hodzeroio]',
);

// ─── 启动命令辅助函数 ───
LaunchCmd _bg(String exe, List<String> args) =>
    LaunchCmd(exe: exe, args: args, background: true);
LaunchCmd _game(String exe, List<String> args) =>
    LaunchCmd(exe: exe, args: args, waitExit: true);
LaunchCmd _daemon(String exe, List<String> args) =>
    LaunchCmd(exe: exe, args: args, background: true);

// ─── 所有游戏类型 ───
// sections 精确对应各游戏真实 segatools.ini 的 section 分类；
// 构建后统一按 section 名首字母排序，保证 UI 展示次序一致。
final List<GameType> gameTypes = _buildGameTypes();

List<GameType> _buildGameTypes() {
  final types = <GameType>[
    GameType(
      id: 'chusan',
      label: 'Chusan',
      detectFile: 'chusanApp.exe',
      gameProcess: 'chusanApp',
      launchCmds: [
        _daemon('inject_x64.exe', [
          '-d',
          '-k',
          'chusanhook_x64.dll',
          'amdaemon.exe',
          '-c',
          'config_common.json',
          'config_server.json',
          'config_client.json',
          'config_cvt.json',
          'config_sp.json',
          'config_hook.json',
        ]),
        _game('inject_x86.exe', [
          '-d',
          '-k',
          'chusanhook_x86.dll',
          'chusanApp.exe',
        ]),
      ],
      serverProcessNames: ['amdaemon.exe'],
      sections: [
        _vfs,
        _aime,
        _vfd,
        _dns,
        _netenv,
        _keychip,
        _pcbid,
        _system,
        _gfx,
        _led15093,
        _led,
        _aimeio,
        _chuniio,
        _io3,
        _ir,
        _slider,
      ],
    ),
    GameType(
      id: 'mai2',
      label: 'Mai2',
      detectFile: 'mai2hook.dll',
      gameProcess: 'sinmai',
      launchCmds: [
        _daemon('inject.exe', [
          '-d',
          '-k',
          'mai2hook.dll',
          'amdaemon.exe',
          '-f',
          '-c',
          'config_common.json',
          'config_server.json',
          'config_client.json',
          'config_hook.json',
        ]),
        _game('inject.exe', [
          '-d',
          '-k',
          'mai2hook.dll',
          'sinmai',
          '-screen-fullscreen',
          '0',
          '-popupwindow',
          '-screen-width',
          '2160',
          '-screen-height',
          '1920',
          '-silent-crashes',
        ]),
      ],
      serverProcessNames: ['amdaemon.exe'],
      sections: [
        _vfs,
        _aime,
        _vfd,
        _dns,
        _netenv,
        _keychip,
        _pcbid,
        _system,
        _led15070,
        _unity,
        _aimeio,
        _mai2io,
        _io4,
        _button,
        _touch,
      ],
    ),
    GameType(
      id: 'mu3',
      label: 'Mu3',
      detectFile: 'mu3hook.dll',
      gameProcess: 'mu3',
      launchCmds: [
        _daemon('inject.exe', [
          '-d',
          '-k',
          'mu3hook.dll',
          'amdaemon.exe',
          '-f',
          '-c',
          'config_common.json',
          'config_server.json',
          'config_client.json',
        ]),
        _game('inject.exe', [
          '-d',
          '-k',
          'mu3hook.dll',
          'mu3',
          '-screen-fullscreen',
          '0',
          '-popupwindow',
          '-screen-width',
          '1080',
          '-screen-height',
          '1920',
        ]),
      ],
      serverProcessNames: ['amdaemon.exe'],
      sections: [
        _vfs,
        _aime,
        _vfd,
        _dns,
        _netenv,
        _keychip,
        _pcbid,
        _system,
        _gfx,
        _unity,
        _led15093,
        _led,
        _aimeio,
        _mu3io,
        _io4,
      ],
    ),
    GameType(
      id: 'chuni',
      label: 'Chuni',
      detectFile: 'chunihook.dll',
      gameProcess: 'chuniApp',
      launchCmds: [
        _bg('inject.exe', [
          '-d',
          '-k',
          'chunihook.dll',
          'aimeReaderHost.exe',
          '-p',
          '12',
        ]),
        _game('inject.exe', ['-d', '-k', 'chunihook.dll', 'chuniApp.exe']),
      ],
      serverProcessNames: ['aimeReaderHost.exe'],
      sections: [
        _vfs,
        _aime,
        _dns,
        _netenv,
        _keychip,
        _pcbid,
        _gfx,
        _led15093,
        _led,
        _aimeio,
        _chuniio,
        _io3,
        _ir,
        _slider,
      ],
    ),
    GameType(
      id: 'idac',
      label: 'IDAC',
      detectFile: 'idachook.dll',
      gameProcess: 'GameProject-Win64-Shipping',
      launchCmds: [
        _daemon('inject.exe', [
          '-d',
          '-k',
          'idachook.dll',
          'amdaemon.exe',
          '-c',
          '%AMDAEMON_CFG%',
        ]),
        _game('inject.exe', [
          '-d',
          '-k',
          'idachook.dll',
          r'..\WindowsNoEditor\GameProject\Binaries\Win64\GameProject-Win64-Shipping.exe',
          '-culture=en',
          'launch=Cabinet',
          'ABSLOG="..\\..\\..\\..\\..\\Userdata\\GameProject.log"',
          '-Master',
          '-UserDir="..\\..\\..\\Userdata"',
          '-NotInstalled',
          '-UNATTENDED',
        ]),
      ],
      serverProcessNames: ['amdaemon.exe'],
      sections: [
        _vfs,
        _aime,
        _dns,
        _netenv,
        _keychip,
        _pcbid,
        _system,
        _ffb,
        _led15070,
        _indrun,
        _aimeio,
        _idacio,
        _io4,
        _xinput,
        _dinput,
      ],
    ),
    GameType(
      id: 'idz',
      label: 'IDZ',
      detectFile: 'idzhook.dll',
      gameProcess: 'InitialD0_DX11_Nu',
      launchCmds: [
        _daemon('inject.exe', [
          '-d',
          '-k',
          'idzhook.dll',
          'amdaemon.exe',
          '-c',
          'configDHCP_Final_Common.json',
          'configDHCP_Final_JP.json',
          'configDHCP_Final_JP_ST1.json',
          'configDHCP_Final_JP_ST2.json',
          'configDHCP_Final_EX.json',
          'configDHCP_Final_EX_ST1.json',
          'configDHCP_Final_EX_ST2.json',
        ]),
        _game('inject.exe', [
          '-d',
          '-k',
          'idzhook.dll',
          'InitialD0_DX11_Nu.exe',
          '-m',
        ]),
      ],
      serverProcessNames: ['amdaemon.exe', 'ServerBoxD8_Nu_x64.exe'],
      sections: [
        _vfs,
        _aime,
        _dns,
        _netenv,
        _keychip,
        _pcbid,
        _ds,
        _gpio,
        _ffb,
        _led15070,
        _gfx,
        _aimeio,
        _idzio,
        _io3,
        _xinput,
        _dinput,
      ],
    ),
    GameType(
      id: 'ekt',
      label: 'EKT',
      detectFile: 'ekthook.dll',
      gameProcess: 'ekt',
      launchCmds: [
        _daemon('inject_x64.exe', [
          '-d',
          '-k',
          'ekthook_x64.dll',
          r'..\PackageBase\amdaemon.exe',
          '-c',
          r'..\PackageBase\config_terminal.json',
          'config_hook.json',
        ]),
        _game('inject_x64.exe', [
          '-d',
          '-k',
          'ekthook_x64.dll',
          'ekt.exe',
          '-terminal',
          '-logfile',
          'terminal.log',
          '-screen-fullscreen',
          '1',
          '-screen-width',
          '1920',
          '-screen-height',
          '1080',
          '-screen-quality',
          'Ultra',
          '-silent-crashes',
        ]),
      ],
      serverProcessNames: ['amdaemon.exe'],
      sections: [
        _vfs,
        _aime,
        _dns,
        _netenv,
        _keychip,
        _system,
        _unity,
        _gfx,
        _printer,
        _flatPanelReader,
        _y3ws,
        _led15093,
        _aimeio,
        _ektio,
        _y3io,
        _io4,
        _keyboard,
      ],
    ),
    GameType(
      id: 'sekito',
      label: 'Sekito',
      detectFile: 'sekitohook.dll',
      gameProcess: 'appTerminal',
      launchCmds: [
        _daemon('inject_x64.exe', [
          '-d',
          '-k',
          'sekitohook_x64.dll',
          r'bin\amdaemon.exe',
          '-c',
          r'bin\config_new.json',
          r'bin\config_video_single.json',
          r'bin\config_video_multi.json',
          r'bin\config_input_sate.json',
          r'bin\config_input_terminal.json',
          r'bin\config_input_terminal_exp.json',
          'config_hook_terminal.json',
        ]),
        _game('inject_x86.exe', [
          '-d',
          '-k',
          'sekitohook_x86.dll',
          r'bin\appTerminal.exe',
        ]),
      ],
      serverProcessNames: ['amdaemon.exe', 'appTerminal.exe'],
      sections: [
        _vfs,
        _aime,
        _aime2,
        _dns,
        _netenv,
        _keychip,
        _pcbid,
        _gpio,
        _eeprom,
        _sram,
        _printer,
        _gfx,
        _flatPanelReader,
        _y3ws,
        _led15093,
        _aimeio,
        _sekitoio,
        _y3io,
        _io4,
        _keyboard,
      ],
    ),
    GameType(
      id: 'diva',
      label: 'Diva',
      detectFile: 'divahook.dll',
      gameProcess: 'diva',
      launchCmds: [
        _game('inject.exe', ['-d', '-k', 'divahook.dll', 'diva.exe']),
      ],
      sections: [
        _vfs,
        _aime,
        _dns,
        _netenv,
        _gpio,
        _keychip,
        _pcbid,
        _touch,
        _gfx,
        _printer,
        _aimeio,
        _divaio,
        _io3,
        _slider,
        _buttons,
        _keyboard,
        _xinput,
        _dinput,
      ],
    ),
    GameType(
      id: 'apm3',
      label: 'APM3',
      detectFile: 'apm3hook.dll',
      gameProcess: 'APMV3System',
      launchCmds: [
        _game('inject.exe', ['-d', '-k', 'apm3hook.dll', 'APM3.exe']),
      ],
      sections: [
        _vfs,
        _aime,
        _vfd,
        _led15093,
        _dns,
        _netenv,
        _keychip,
        _pcbid,
        _system,
        _touch,
        _unity,
        _mount,
        _video,
        _aimeio,
        _apm3io,
        _io4,
        _keyboard,
        _xinput,
        _dinput,
      ],
    ),
    GameType(
      id: 'carol',
      label: 'Carol',
      detectFile: 'carolhook.dll',
      gameProcess: 'carol_nu',
      launchCmds: [
        _bg('inject.exe', [
          '-d',
          '-k',
          'carolhook.dll',
          'aimeReaderHost.exe',
          '-p',
          '10',
        ]),
        _game('inject.exe', ['-d', '-k', 'carolhook.dll', 'carol_nu.exe']),
      ],
      serverProcessNames: ['aimeReaderHost.exe'],
      sections: [
        _vfs,
        _aime,
        _dns,
        _netenv,
        _gpio,
        _keychip,
        _pcbid,
        _gfx,
        _aimeio,
        _io3,
      ],
    ),
    GameType(
      id: 'cm',
      label: 'CM',
      detectFile: 'cmhook.dll',
      gameProcess: 'CardMaker',
      launchCmds: [
        _daemon('inject.exe', [
          '-d',
          '-k',
          'cmhook.dll',
          'amdaemon.exe',
          '-c',
          'config_common.json',
          'config_server.json',
          'config_client.json',
          'config_hook.json',
        ]),
        _game('inject.exe', [
          '-d',
          '-k',
          'cmhook.dll',
          'CardMaker.exe',
          '-screen-fullscreen',
          '0',
          '-popupwindow',
          '-screen-width',
          '1080',
          '-screen-height',
          '1920',
        ]),
      ],
      serverProcessNames: ['amdaemon.exe'],
      sections: [
        _vfs,
        _aime,
        _vfd,
        _dns,
        _netenv,
        _keychip,
        _pcbid,
        _system,
        _touch,
        _unity,
        _printer,
        _aimeio,
        _io4,
      ],
    ),
    GameType(
      id: 'cxb',
      label: 'CXB',
      detectFile: 'cxbhook.dll',
      gameProcess: 'Rev_v11',
      launchCmds: [
        _game('inject.exe', ['-d', '-k', 'cxbhook.dll', 'Rev_v11.exe']),
      ],
      sections: [
        _vfs,
        _aime,
        _led,
        _dns,
        _netenv,
        _keychip,
        _pcbid,
        _eeprom,
        _sram,
        _gfx,
        _aimeio,
        _cxbio,
        _revio,
      ],
    ),
    GameType(
      id: 'fgo',
      label: 'FGO',
      detectFile: 'fgohook.dll',
      gameProcess: 'ago',
      launchCmds: [
        _game('inject.exe', ['-d', '-k', 'fgohook.dll', 'ago.exe']),
      ],
      sections: [
        _vfs,
        _aime,
        _vfd,
        _deckReader,
        _ftdi,
        _led15093,
        _dns,
        _netenv,
        _keychip,
        _pcbid,
        _system,
        _gfx,
        _touch,
        _printer,
        _aimeio,
        _fgoio,
        _io4,
        _xinput,
        _keyboard,
      ],
    ),
    GameType(
      id: 'kemono',
      label: 'Kemono',
      detectFile: 'kemonohook.dll',
      gameProcess: 'Parade',
      launchCmds: [
        _daemon('inject_x64.exe', [
          '-d',
          '-k',
          'kemonohook_x64.dll',
          'amdaemon.exe',
          '-c',
          'config.json',
        ]),
        _game('inject_x86.exe', [
          '-d',
          '-k',
          'kemonohook_x86.dll',
          r'UnityApp\Parade',
          '-screen-fullscreen',
          '0',
          '-popupwindow',
          '-screen-width',
          '720',
          '-screen-height',
          '1280',
          '-silent-crashes',
        ]),
      ],
      serverProcessNames: ['amdaemon.exe'],
      sections: [
        _vfs,
        _aime,
        _vfd,
        _dns,
        _netenv,
        _keychip,
        _pcbid,
        _gpio,
        _unity,
        _printer,
        _led15093,
        _aimeio,
        _kemonoio,
        _io3,
      ],
    ),
    GameType(
      id: 'mercury',
      label: 'Mercury',
      detectFile: 'mercuryhook.dll',
      gameProcess: 'Mercury-Win64-Shipping',
      launchCmds: [
        _daemon('inject.exe', [
          '-d',
          '-k',
          'mercuryhook.dll',
          'amdaemon.exe',
          '-c',
          'config.json',
          'config_lan_install_client.json',
          'config_lan_install_server.json',
          'config_video_clone.json',
          'config_video_dual.json',
          'config_video_clone_flip.json',
          'config_video_dual_flip.json',
          'config_region_exp.json',
          'config_region_chn.json',
          'config_region_jpn.json',
        ]),
        _game('inject.exe', [
          '-d',
          '-k',
          'mercuryhook.dll',
          r'..\WindowsNoEditor\Mercury\Binaries\Win64\Mercury-Win64-Shipping.exe',
        ]),
      ],
      serverProcessNames: ['amdaemon.exe'],
      sections: [
        _vfs,
        _aime,
        _vfd,
        _dns,
        _netenv,
        _keychip,
        _pcbid,
        _system,
        _gfx,
        _touch,
        _elizabeth,
        _aimeio,
        _mercuryio,
        _io4,
      ],
    ),
    GameType(
      id: 'swdc',
      label: 'SWDC',
      detectFile: 'swdchook.dll',
      gameProcess: 'Todoroki-Win64-Shipping',
      launchCmds: [
        _game('inject.exe', ['-d', '-k', 'swdchook.dll', 'SWDC.exe']),
      ],
      sections: [
        _vfs,
        _aime,
        _vfd,
        _dns,
        _netenv,
        _keychip,
        _pcbid,
        _system,
        _ffb,
        _aimeio,
        _swdcio,
        _io4,
        _xinput,
        _dinput,
      ],
    ),
    GameType(
      id: 'tokyo',
      label: 'Tokyo',
      detectFile: 'tokyohook.dll',
      gameProcess: 'app',
      launchCmds: [
        _game('inject.exe', ['-d', '-k', 'tokyohook.dll', 'TokyoGame.exe']),
      ],
      sections: [
        _vfs,
        _dns,
        _netenv,
        _keychip,
        _pcbid,
        _system,
        _led15093,
        _zinput,
        _aimeio,
        _tokyoio,
        _io4,
        _keyboard,
      ],
    ),
    GameType(
      id: 'hodzero',
      label: 'Hodzero',
      detectFile: 'hodzerohook.dll',
      gameProcess: 'Hodzero-Win64-Shipping',
      launchCmds: [
        _daemon('inject.exe', [
          '-d',
          '-k',
          'hodzerohook.dll',
          r'WindowsNoEditor\AMDaemon\amdaemon.exe',
          '-c',
          r'WindowsNoEditor\AMDaemon\config.json',
          'config_hook.json',
        ]),
        _game('inject.exe', [
          '-d',
          '-k',
          'hodzerohook.dll',
          r'WindowsNoEditor\Hodzero\Binaries\Win64\Hodzero-Win64-Shipping.exe',
          '-launch=cabinet',
          r'ABSLOG="..\..\UserData\Hodzero.log"',
          r'-UserDir="WindowsNoEditor\Hodzero\Userdata"',
          '-NotInstalled',
          '-UNATTENDED',
        ]),
      ],
      serverProcessNames: ['amdaemon.exe'],
      sections: [
        _vfs,
        _aime,
        _vfd,
        _dns,
        _netenv,
        _keychip,
        _pcbid,
        _system,
        _gun,
        _led15070,
        _aimeio,
        _hodzeroio,
        _io4,
        _xinput,
        _keyboard,
      ],
    ),
  ];

  // 按 section 名首字母统一排序，保证 UI 次序一致
  for (final gt in types) {
    gt.sections.sort((a, b) => a.name.compareTo(b.name));
  }
  return types;
}

GameType? findGameTypeByFile(String fileName) {
  for (final gt in gameTypes) {
    if (gt.detectFile == fileName) return gt;
  }
  return null;
}

GameType? findGameTypeById(String id) {
  for (final gt in gameTypes) {
    if (gt.id == id) return gt;
  }
  return null;
}

/// 按 label 首字母排序的游戏类型列表，供下拉框（variety 选择）使用。
/// 需要「缺省/DEFAULT」置顶的弹窗，应手动把该项放在本列表之前。
final List<GameType> sortedGameTypes = [...gameTypes]
  ..sort((a, b) => a.label.toLowerCase().compareTo(b.label.toLowerCase()));
