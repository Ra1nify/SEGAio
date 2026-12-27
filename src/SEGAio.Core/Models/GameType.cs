namespace SEGAio.Models;

/// <summary>INI section 定义（名称 + UI 显示标签）。全量数据在 GameTypes 注册表中。</summary>
public sealed record SectionDef(string Name)
{
    public string Label => $"[{Name}]";
}

/// <summary>一条启动命令（与 Flutter 版 registry 的 LaunchCmd 对应）。</summary>
public sealed record LaunchCmd(
    string Exe,
    IReadOnlyList<string> Args,
    bool WaitExit = false,
    bool Background = false);

/// <summary>游戏种类定义：检测文件、主进程名、启动命令、待清理守护进程、section 列表。</summary>
public sealed record GameType(
    string Id,
    string Label,
    string DetectFile,
    string GameProcess,
    IReadOnlyList<LaunchCmd> LaunchCmds,
    IReadOnlyList<string> ServerProcessNames,
    IReadOnlyList<SectionDef> Sections);

/// <summary>
/// 全部游戏种类注册表。数据由移植阶段自 Flutter 版 lib/config/registry.dart
/// 全量平移（19 个种类，含 hodzero）；sections 按名称首字母排序的要求保留。
/// </summary>
public static class GameTypes
{
    public static IReadOnlyList<GameType> All { get; internal set; } = BuildAll();

    // 与 Dart 版 _bg/_daemon（background:true）、_game（waitExit:true）对应。
    private static LaunchCmd Bg(string exe, params string[] args) => new(exe, args, Background: true);

    private static LaunchCmd Daemon(string exe, params string[] args) => new(exe, args, Background: true);

    private static LaunchCmd Game(string exe, params string[] args) => new(exe, args, WaitExit: true);

    private static SectionDef S(string name) => new(name);

    private static IReadOnlyList<GameType> BuildAll()
    {
        GameType[] types =
        [
            new GameType(
                Id: "chusan",
                Label: "Chusan",
                DetectFile: "chusanApp.exe",
                GameProcess: "chusanApp",
                LaunchCmds:
                [
                    Daemon(
                        "inject_x64.exe",
                        "-d",
                        "-k",
                        "chusanhook_x64.dll",
                        "amdaemon.exe",
                        "-c",
                        "config_common.json",
                        "config_server.json",
                        "config_client.json",
                        "config_cvt.json",
                        "config_sp.json",
                        "config_hook.json"
                    ),
                    Game(
                        "inject_x86.exe",
                        "-d",
                        "-k",
                        "chusanhook_x86.dll",
                        "chusanApp.exe"
                    ),
                ],
                ServerProcessNames: ["amdaemon.exe"],
                Sections:
                [
                    S("vfs"), S("aime"), S("vfd"), S("dns"), S("netenv"), S("keychip"), S("pcbid"),
                    S("system"), S("gfx"), S("led15093"), S("led"), S("aimeio"), S("chuniio"),
                    S("io3"), S("ir"), S("slider"),
                ]),
            new GameType(
                Id: "mai2",
                Label: "Mai2",
                DetectFile: "mai2hook.dll",
                GameProcess: "sinmai",
                LaunchCmds:
                [
                    Daemon(
                        "inject.exe",
                        "-d",
                        "-k",
                        "mai2hook.dll",
                        "amdaemon.exe",
                        "-f",
                        "-c",
                        "config_common.json",
                        "config_server.json",
                        "config_client.json",
                        "config_hook.json"
                    ),
                    Game(
                        "inject.exe",
                        "-d",
                        "-k",
                        "mai2hook.dll",
                        "sinmai",
                        "-screen-fullscreen",
                        "0",
                        "-popupwindow",
                        "-screen-width",
                        "2160",
                        "-screen-height",
                        "1920",
                        "-silent-crashes"
                    ),
                ],
                ServerProcessNames: ["amdaemon.exe"],
                Sections:
                [
                    S("vfs"), S("aime"), S("vfd"), S("dns"), S("netenv"), S("keychip"), S("pcbid"),
                    S("system"), S("led15070"), S("unity"), S("aimeio"), S("mai2io"), S("io4"),
                    S("button"), S("touch"),
                ]),
            new GameType(
                Id: "mu3",
                Label: "Mu3",
                DetectFile: "mu3hook.dll",
                GameProcess: "mu3",
                LaunchCmds:
                [
                    Daemon(
                        "inject.exe",
                        "-d",
                        "-k",
                        "mu3hook.dll",
                        "amdaemon.exe",
                        "-f",
                        "-c",
                        "config_common.json",
                        "config_server.json",
                        "config_client.json"
                    ),
                    Game(
                        "inject.exe",
                        "-d",
                        "-k",
                        "mu3hook.dll",
                        "mu3",
                        "-screen-fullscreen",
                        "0",
                        "-popupwindow",
                        "-screen-width",
                        "1080",
                        "-screen-height",
                        "1920"
                    ),
                ],
                ServerProcessNames: ["amdaemon.exe"],
                Sections:
                [
                    S("vfs"), S("aime"), S("vfd"), S("dns"), S("netenv"), S("keychip"), S("pcbid"),
                    S("system"), S("gfx"), S("unity"), S("led15093"), S("led"), S("aimeio"),
                    S("mu3io"), S("io4"),
                ]),
            new GameType(
                Id: "chuni",
                Label: "Chuni",
                DetectFile: "chunihook.dll",
                GameProcess: "chuniApp",
                LaunchCmds:
                [
                    Bg(
                        "inject.exe",
                        "-d",
                        "-k",
                        "chunihook.dll",
                        "aimeReaderHost.exe",
                        "-p",
                        "12"
                    ),
                    Game(
                        "inject.exe",
                        "-d",
                        "-k",
                        "chunihook.dll",
                        "chuniApp.exe"
                    ),
                ],
                ServerProcessNames: ["aimeReaderHost.exe"],
                Sections:
                [
                    S("vfs"), S("aime"), S("dns"), S("netenv"), S("keychip"), S("pcbid"), S("gfx"),
                    S("led15093"), S("led"), S("aimeio"), S("chuniio"), S("io3"), S("ir"), S("slider"),
                ]),
            new GameType(
                Id: "idac",
                Label: "IDAC",
                DetectFile: "idachook.dll",
                GameProcess: "GameProject-Win64-Shipping",
                LaunchCmds:
                [
                    Daemon(
                        "inject.exe",
                        "-d",
                        "-k",
                        "idachook.dll",
                        "amdaemon.exe",
                        "-c",
                        "%AMDAEMON_CFG%"
                    ),
                    Game(
                        "inject.exe",
                        "-d",
                        "-k",
                        "idachook.dll",
                        "..\\WindowsNoEditor\\GameProject\\Binaries\\Win64\\GameProject-Win64-Shipping.exe",
                        "-culture=en",
                        "launch=Cabinet",
                        "ABSLOG=\"..\\..\\..\\..\\..\\Userdata\\GameProject.log\"",
                        "-Master",
                        "-UserDir=\"..\\..\\..\\Userdata\"",
                        "-NotInstalled",
                        "-UNATTENDED"
                    ),
                ],
                ServerProcessNames: ["amdaemon.exe"],
                Sections:
                [
                    S("vfs"), S("aime"), S("dns"), S("netenv"), S("keychip"), S("pcbid"), S("system"),
                    S("ffb"), S("led15070"), S("indrun"), S("aimeio"), S("idacio"), S("io4"),
                    S("xinput"), S("dinput"),
                ]),
            new GameType(
                Id: "idz",
                Label: "IDZ",
                DetectFile: "idzhook.dll",
                GameProcess: "InitialD0_DX11_Nu",
                LaunchCmds:
                [
                    Daemon(
                        "inject.exe",
                        "-d",
                        "-k",
                        "idzhook.dll",
                        "amdaemon.exe",
                        "-c",
                        "configDHCP_Final_Common.json",
                        "configDHCP_Final_JP.json",
                        "configDHCP_Final_JP_ST1.json",
                        "configDHCP_Final_JP_ST2.json",
                        "configDHCP_Final_EX.json",
                        "configDHCP_Final_EX_ST1.json",
                        "configDHCP_Final_EX_ST2.json"
                    ),
                    Game(
                        "inject.exe",
                        "-d",
                        "-k",
                        "idzhook.dll",
                        "InitialD0_DX11_Nu.exe",
                        "-m"
                    ),
                ],
                ServerProcessNames: ["amdaemon.exe", "ServerBoxD8_Nu_x64.exe"],
                Sections:
                [
                    S("vfs"), S("aime"), S("dns"), S("netenv"), S("keychip"), S("pcbid"), S("ds"),
                    S("gpio"), S("ffb"), S("led15070"), S("gfx"), S("aimeio"), S("idzio"), S("io3"),
                    S("xinput"), S("dinput"),
                ]),
            new GameType(
                Id: "ekt",
                Label: "EKT",
                DetectFile: "ekthook.dll",
                GameProcess: "ekt",
                LaunchCmds:
                [
                    Daemon(
                        "inject_x64.exe",
                        "-d",
                        "-k",
                        "ekthook_x64.dll",
                        "..\\PackageBase\\amdaemon.exe",
                        "-c",
                        "..\\PackageBase\\config_terminal.json",
                        "config_hook.json"
                    ),
                    Game(
                        "inject_x64.exe",
                        "-d",
                        "-k",
                        "ekthook_x64.dll",
                        "ekt.exe",
                        "-terminal",
                        "-logfile",
                        "terminal.log",
                        "-screen-fullscreen",
                        "1",
                        "-screen-width",
                        "1920",
                        "-screen-height",
                        "1080",
                        "-screen-quality",
                        "Ultra",
                        "-silent-crashes"
                    ),
                ],
                ServerProcessNames: ["amdaemon.exe"],
                Sections:
                [
                    S("vfs"), S("aime"), S("dns"), S("netenv"), S("keychip"), S("system"), S("unity"),
                    S("gfx"), S("printer"), S("flatPanelReader"), S("y3ws"), S("led15093"),
                    S("aimeio"), S("ektio"), S("y3io"), S("io4"), S("keyboard"),
                ]),
            new GameType(
                Id: "sekito",
                Label: "Sekito",
                DetectFile: "sekitohook.dll",
                GameProcess: "appTerminal",
                LaunchCmds:
                [
                    Daemon(
                        "inject_x64.exe",
                        "-d",
                        "-k",
                        "sekitohook_x64.dll",
                        "bin\\amdaemon.exe",
                        "-c",
                        "bin\\config_new.json",
                        "bin\\config_video_single.json",
                        "bin\\config_video_multi.json",
                        "bin\\config_input_sate.json",
                        "bin\\config_input_terminal.json",
                        "bin\\config_input_terminal_exp.json",
                        "config_hook_terminal.json"
                    ),
                    Game(
                        "inject_x86.exe",
                        "-d",
                        "-k",
                        "sekitohook_x86.dll",
                        "bin\\appTerminal.exe"
                    ),
                ],
                ServerProcessNames: ["amdaemon.exe", "appTerminal.exe"],
                Sections:
                [
                    S("vfs"), S("aime"), S("aime2"), S("dns"), S("netenv"), S("keychip"), S("pcbid"),
                    S("gpio"), S("eeprom"), S("sram"), S("printer"), S("gfx"), S("flatPanelReader"),
                    S("y3ws"), S("led15093"), S("aimeio"), S("sekitoio"), S("y3io"), S("io4"),
                    S("keyboard"),
                ]),
            new GameType(
                Id: "diva",
                Label: "Diva",
                DetectFile: "divahook.dll",
                GameProcess: "diva",
                LaunchCmds:
                [
                    Game(
                        "inject.exe",
                        "-d",
                        "-k",
                        "divahook.dll",
                        "diva.exe"
                    ),
                ],
                ServerProcessNames: [],
                Sections:
                [
                    S("vfs"), S("aime"), S("dns"), S("netenv"), S("gpio"), S("keychip"), S("pcbid"),
                    S("touch"), S("gfx"), S("printer"), S("aimeio"), S("divaio"), S("io3"),
                    S("slider"), S("buttons"), S("keyboard"), S("xinput"), S("dinput"),
                ]),
            new GameType(
                Id: "apm3",
                Label: "APM3",
                DetectFile: "apm3hook.dll",
                GameProcess: "APMV3System",
                LaunchCmds:
                [
                    Game(
                        "inject.exe",
                        "-d",
                        "-k",
                        "apm3hook.dll",
                        "APM3.exe"
                    ),
                ],
                ServerProcessNames: [],
                Sections:
                [
                    S("vfs"), S("aime"), S("vfd"), S("led15093"), S("dns"), S("netenv"), S("keychip"),
                    S("pcbid"), S("system"), S("touch"), S("unity"), S("mount"), S("video"),
                    S("aimeio"), S("apm3io"), S("io4"), S("keyboard"), S("xinput"), S("dinput"),
                ]),
            new GameType(
                Id: "carol",
                Label: "Carol",
                DetectFile: "carolhook.dll",
                GameProcess: "carol_nu",
                LaunchCmds:
                [
                    Bg(
                        "inject.exe",
                        "-d",
                        "-k",
                        "carolhook.dll",
                        "aimeReaderHost.exe",
                        "-p",
                        "10"
                    ),
                    Game(
                        "inject.exe",
                        "-d",
                        "-k",
                        "carolhook.dll",
                        "carol_nu.exe"
                    ),
                ],
                ServerProcessNames: ["aimeReaderHost.exe"],
                Sections:
                [
                    S("vfs"), S("aime"), S("dns"), S("netenv"), S("gpio"), S("keychip"), S("pcbid"),
                    S("gfx"), S("aimeio"), S("io3"),
                ]),
            new GameType(
                Id: "cm",
                Label: "CM",
                DetectFile: "cmhook.dll",
                GameProcess: "CardMaker",
                LaunchCmds:
                [
                    Daemon(
                        "inject.exe",
                        "-d",
                        "-k",
                        "cmhook.dll",
                        "amdaemon.exe",
                        "-c",
                        "config_common.json",
                        "config_server.json",
                        "config_client.json",
                        "config_hook.json"
                    ),
                    Game(
                        "inject.exe",
                        "-d",
                        "-k",
                        "cmhook.dll",
                        "CardMaker.exe",
                        "-screen-fullscreen",
                        "0",
                        "-popupwindow",
                        "-screen-width",
                        "1080",
                        "-screen-height",
                        "1920"
                    ),
                ],
                ServerProcessNames: ["amdaemon.exe"],
                Sections:
                [
                    S("vfs"), S("aime"), S("vfd"), S("dns"), S("netenv"), S("keychip"), S("pcbid"),
                    S("system"), S("touch"), S("unity"), S("printer"), S("aimeio"), S("io4"),
                ]),
            new GameType(
                Id: "cxb",
                Label: "CXB",
                DetectFile: "cxbhook.dll",
                GameProcess: "Rev_v11",
                LaunchCmds:
                [
                    Game(
                        "inject.exe",
                        "-d",
                        "-k",
                        "cxbhook.dll",
                        "Rev_v11.exe"
                    ),
                ],
                ServerProcessNames: [],
                Sections:
                [
                    S("vfs"), S("aime"), S("led"), S("dns"), S("netenv"), S("keychip"), S("pcbid"),
                    S("eeprom"), S("sram"), S("gfx"), S("aimeio"), S("cxbio"), S("revio"),
                ]),
            new GameType(
                Id: "fgo",
                Label: "FGO",
                DetectFile: "fgohook.dll",
                GameProcess: "ago",
                LaunchCmds:
                [
                    Game(
                        "inject.exe",
                        "-d",
                        "-k",
                        "fgohook.dll",
                        "ago.exe"
                    ),
                ],
                ServerProcessNames: [],
                Sections:
                [
                    S("vfs"), S("aime"), S("vfd"), S("deckReader"), S("ftdi"), S("led15093"), S("dns"),
                    S("netenv"), S("keychip"), S("pcbid"), S("system"), S("gfx"), S("touch"),
                    S("printer"), S("aimeio"), S("fgoio"), S("io4"), S("xinput"), S("keyboard"),
                ]),
            new GameType(
                Id: "kemono",
                Label: "Kemono",
                DetectFile: "kemonohook.dll",
                GameProcess: "Parade",
                LaunchCmds:
                [
                    Daemon(
                        "inject_x64.exe",
                        "-d",
                        "-k",
                        "kemonohook_x64.dll",
                        "amdaemon.exe",
                        "-c",
                        "config.json"
                    ),
                    Game(
                        "inject_x86.exe",
                        "-d",
                        "-k",
                        "kemonohook_x86.dll",
                        "UnityApp\\Parade",
                        "-screen-fullscreen",
                        "0",
                        "-popupwindow",
                        "-screen-width",
                        "720",
                        "-screen-height",
                        "1280",
                        "-silent-crashes"
                    ),
                ],
                ServerProcessNames: ["amdaemon.exe"],
                Sections:
                [
                    S("vfs"), S("aime"), S("vfd"), S("dns"), S("netenv"), S("keychip"), S("pcbid"),
                    S("gpio"), S("unity"), S("printer"), S("led15093"), S("aimeio"), S("kemonoio"),
                    S("io3"),
                ]),
            new GameType(
                Id: "mercury",
                Label: "Mercury",
                DetectFile: "mercuryhook.dll",
                GameProcess: "Mercury-Win64-Shipping",
                LaunchCmds:
                [
                    Daemon(
                        "inject.exe",
                        "-d",
                        "-k",
                        "mercuryhook.dll",
                        "amdaemon.exe",
                        "-c",
                        "config.json",
                        "config_lan_install_client.json",
                        "config_lan_install_server.json",
                        "config_video_clone.json",
                        "config_video_dual.json",
                        "config_video_clone_flip.json",
                        "config_video_dual_flip.json",
                        "config_region_exp.json",
                        "config_region_chn.json",
                        "config_region_jpn.json"
                    ),
                    Game(
                        "inject.exe",
                        "-d",
                        "-k",
                        "mercuryhook.dll",
                        "..\\WindowsNoEditor\\Mercury\\Binaries\\Win64\\Mercury-Win64-Shipping.exe"
                    ),
                ],
                ServerProcessNames: ["amdaemon.exe"],
                Sections:
                [
                    S("vfs"), S("aime"), S("vfd"), S("dns"), S("netenv"), S("keychip"), S("pcbid"),
                    S("system"), S("gfx"), S("touch"), S("elizabeth"), S("aimeio"), S("mercuryio"),
                    S("io4"),
                ]),
            new GameType(
                Id: "swdc",
                Label: "SWDC",
                DetectFile: "swdchook.dll",
                GameProcess: "Todoroki-Win64-Shipping",
                LaunchCmds:
                [
                    Game(
                        "inject.exe",
                        "-d",
                        "-k",
                        "swdchook.dll",
                        "SWDC.exe"
                    ),
                ],
                ServerProcessNames: [],
                Sections:
                [
                    S("vfs"), S("aime"), S("vfd"), S("dns"), S("netenv"), S("keychip"), S("pcbid"),
                    S("system"), S("ffb"), S("aimeio"), S("swdcio"), S("io4"), S("xinput"),
                    S("dinput"),
                ]),
            new GameType(
                Id: "tokyo",
                Label: "Tokyo",
                DetectFile: "tokyohook.dll",
                GameProcess: "app",
                LaunchCmds:
                [
                    Game(
                        "inject.exe",
                        "-d",
                        "-k",
                        "tokyohook.dll",
                        "TokyoGame.exe"
                    ),
                ],
                ServerProcessNames: [],
                Sections:
                [
                    S("vfs"), S("dns"), S("netenv"), S("keychip"), S("pcbid"), S("system"),
                    S("led15093"), S("zinput"), S("aimeio"), S("tokyoio"), S("io4"), S("keyboard"),
                ]),
            new GameType(
                Id: "hodzero",
                Label: "Hodzero",
                DetectFile: "hodzerohook.dll",
                GameProcess: "Hodzero-Win64-Shipping",
                LaunchCmds:
                [
                    Daemon(
                        "inject.exe",
                        "-d",
                        "-k",
                        "hodzerohook.dll",
                        "WindowsNoEditor\\AMDaemon\\amdaemon.exe",
                        "-c",
                        "WindowsNoEditor\\AMDaemon\\config.json",
                        "config_hook.json"
                    ),
                    Game(
                        "inject.exe",
                        "-d",
                        "-k",
                        "hodzerohook.dll",
                        "WindowsNoEditor\\Hodzero\\Binaries\\Win64\\Hodzero-Win64-Shipping.exe",
                        "-launch=cabinet",
                        "ABSLOG=\"..\\..\\UserData\\Hodzero.log\"",
                        "-UserDir=\"WindowsNoEditor\\Hodzero\\Userdata\"",
                        "-NotInstalled",
                        "-UNATTENDED"
                    ),
                ],
                ServerProcessNames: ["amdaemon.exe"],
                Sections:
                [
                    S("vfs"), S("aime"), S("vfd"), S("dns"), S("netenv"), S("keychip"), S("pcbid"),
                    S("system"), S("gun"), S("led15070"), S("aimeio"), S("hodzeroio"), S("io4"),
                    S("xinput"), S("keyboard"),
                ]),
        ];

        // 按 section 名统一排序，保证 UI 次序一致（与 Dart 版 _buildGameTypes 末尾逻辑一致，Ordinal 等价于 ASCII 名的 compareTo）。
        return types
            .Select(gt => gt with { Sections = gt.Sections.OrderBy(s => s.Name, StringComparer.Ordinal).ToList() })
            .ToList();
    }

    public static GameType? FindById(string id) =>
        All.FirstOrDefault(g => string.Equals(g.Id, id, StringComparison.OrdinalIgnoreCase));

    public static GameType? FindByFile(string fileName) =>
        All.FirstOrDefault(g => string.Equals(g.DetectFile, fileName, StringComparison.OrdinalIgnoreCase));

    public static IReadOnlyList<GameType> SortedByLabel =>
        All.OrderBy(g => g.Label, StringComparer.OrdinalIgnoreCase).ToList();
}
