using SEGAio.Models;

namespace SEGAio.Pages;

public enum FieldPickerKind
{
    Folder,
    FileDll,
    AnyFile,
}

/// <summary>
/// 校验器等元数据。所有数据逐文件平移自 lib/config/sections/*.dart。
/// </summary>
public sealed class CatalogField
{
    public required FieldDef Def { get; init; }

    /// <summary>null = 所有 gameType 可见；否则仅列出的 gameType（小写 id）。</summary>
    public IReadOnlySet<string>? GameTypes { get; init; }

    /// <summary>值依赖可见性：参数为本 section 当前值字典（含以 __ 开头的伪字段）。</summary>
    public Func<IReadOnlyDictionary<string, string>, bool>? VisibleWhen { get; init; }

    /// <summary>保存条件（伪字段以 __ 开头自动不保存）；null = 总是保存。</summary>
    public Func<IReadOnlyDictionary<string, string>, bool>? SaveWhen { get; init; }

    /// <summary>值依赖启用状态（如 netenv.addrSuffix 仅 enable=1 时可用）。</summary>
    public Func<IReadOnlyDictionary<string, string>, bool>? EnabledWhen { get; init; }

    public FieldPickerKind Picker { get; init; } = FieldPickerKind.Folder;

    /// <summary>Kind=Text 时渲染为 NumberBox。</summary>
    public bool IsNumber { get; init; }
    public int Min { get; init; }
    public int Max { get; init; } = int.MaxValue;

    /// <summary>Kind=Text 时渲染为 Slider（值整数化写入），与 IsNumber 互斥使用。</summary>
    public (double Min, double Max)? SliderRange { get; init; }

    /// <summary>dns.default 的预置下拉（显示名→值；Custom 值为启用自由输入的哨兵）。</summary>
    public IReadOnlyDictionary<string, string>? Presets { get; init; }

    /// <summary>Combo 的 (存储值, 显示文本) 对；null 时用 Def.Options（值=显示文本）。</summary>
    public IReadOnlyList<(string Value, string Label)>? ComboOptions { get; init; }

    /// <summary>(值, 项目路径) → 错误文本（null=无错误）。</summary>
    public Func<string, string?, string?>? Validator { get; init; }

    /// <summary>值为空时不写入 ini（io3 键位、slider 等 Flutter 版的跳过空值语义）。</summary>
    public bool OmitWhenEmpty { get; init; }

    public CatalogField WithComboOptions((string Value, string Label)[] options) => new()
    {
        Def = Def,
        GameTypes = GameTypes,
        VisibleWhen = VisibleWhen,
        SaveWhen = SaveWhen,
        EnabledWhen = EnabledWhen,
        Picker = Picker,
        IsNumber = IsNumber,
        Min = Min,
        Max = Max,
        SliderRange = SliderRange,
        Presets = Presets,
        ComboOptions = options,
        Validator = Validator,
        OmitWhenEmpty = OmitWhenEmpty,
    };
}

/// <summary>
/// 全部 section 的字段描述符表（62 个 section 名）。由 Flutter 版 30 个
/// section 文件逐文件平移：字段名/标签/类型/默认值/选项与各文件 _load() 的
/// 回落默认（getBool/getInt/rawGetOrDefault 的 fallback）一致。
/// </summary>
public static class ConfigSectionCatalog
{
    public static readonly string[] AllGameTypeIds =
    [
        "chusan", "mai2", "mu3", "chuni", "idac", "idz", "ekt", "sekito", "diva",
        "apm3", "carol", "cm", "cxb", "fgo", "kemono", "mercury", "swdc", "tokyo", "hodzero",
    ];

    private static readonly Dictionary<string, List<CatalogField>> BySection = Build();

    /// <summary>Catalog 覆盖的 section 名（与 Flutter modify_page 的 switch 全集一致）。</summary>
    public static IReadOnlyCollection<string> SectionNames => BySection.Keys;

    /// <summary>描述符字段总数（含参数化展开的 cell/按键/触摸格等循环生成项）。</summary>
    public static int TotalFieldCount => BySection.Values.Sum(l => l.Count);

    /// <summary>取某 section 在指定 gameType 下渲染的字段集（键盘额外 ini 键由页面层追加）。</summary>
    public static IReadOnlyList<CatalogField> GetFields(string section, string gameType)
    {
        if (!BySection.TryGetValue(section, out var list)) return Array.Empty<CatalogField>();
        var gt = (gameType ?? "").ToLowerInvariant();
        var result = new List<CatalogField>();
        foreach (var f in list)
        {
            if (f.GameTypes is not null && !f.GameTypes.Contains(gt)) continue;
            // io3.mode：idz 为 keyboard/xinput/dinput，diva 为 keyboard/mouse（Flutter io3_section）。
            if (section == "io3" && f.Def.Key == "mode" && gt == "diva")
            {
                result.Add(f.WithComboOptions([("keyboard", "keyboard"), ("mouse", "mouse")])); // 数组目标类型
            }
            else
            {
                result.Add(f);
            }
        }
        return result;
    }

    // ── 构造辅助 ──────────────────────────────────────────────────────

    private static HashSet<string> Only(params string[] ids) =>
        new(ids.Select(i => i.ToLowerInvariant()));

    private static HashSet<string> Except(params string[] ids) =>
        new(AllGameTypeIds.Where(i => !ids.Contains(i, StringComparer.OrdinalIgnoreCase)));

    private static CatalogField Txt(string sec, string key, string label, string def = "",
        IReadOnlySet<string>? games = null,
        Func<IReadOnlyDictionary<string, string>, bool>? visible = null,
        Func<IReadOnlyDictionary<string, string>, bool>? save = null)
        => new()
        {
            Def = new FieldDef(sec, key, label, FieldKind.Text, def),
            GameTypes = games, VisibleWhen = visible, SaveWhen = save,
        };

    private static CatalogField Tgl(string sec, string key, string label, bool defBool = false,
        IReadOnlySet<string>? games = null,
        Func<IReadOnlyDictionary<string, string>, bool>? visible = null,
        Func<IReadOnlyDictionary<string, string>, bool>? save = null)
        => new()
        {
            Def = new FieldDef(sec, key, label, FieldKind.Toggle, "", defBool),
            GameTypes = games, VisibleWhen = visible, SaveWhen = save,
        };

    private static CatalogField Pth(string sec, string key, string label,
        FieldPickerKind picker = FieldPickerKind.Folder,
        IReadOnlySet<string>? games = null,
        Func<IReadOnlyDictionary<string, string>, bool>? visible = null,
        Func<IReadOnlyDictionary<string, string>, bool>? save = null)
        => new()
        {
            Def = new FieldDef(sec, key, label, FieldKind.Path),
            GameTypes = games, VisibleWhen = visible, SaveWhen = save, Picker = picker,
        };

    private static CatalogField Vk(string sec, string key, string label, string def = "",
        IReadOnlySet<string>? games = null, bool omitEmpty = false,
        Func<IReadOnlyDictionary<string, string>, bool>? visible = null,
        Func<IReadOnlyDictionary<string, string>, bool>? save = null)
        => new()
        {
            Def = new FieldDef(sec, key, label, FieldKind.Vk, def),
            GameTypes = games, VisibleWhen = visible, SaveWhen = save, OmitWhenEmpty = omitEmpty,
        };

    /// <summary>点击网格格子字段（slider/touch）：由 FieldRowFactory.CreateGridSection 整段渲染。</summary>
    private static CatalogField GridVk(string sec, string key, string label, string def = "",
        IReadOnlySet<string>? games = null, bool omitEmpty = false,
        Func<IReadOnlyDictionary<string, string>, bool>? visible = null,
        Func<IReadOnlyDictionary<string, string>, bool>? save = null)
        => new()
        {
            Def = new FieldDef(sec, key, label, FieldKind.GridVk, def),
            GameTypes = games, VisibleWhen = visible, SaveWhen = save, OmitWhenEmpty = omitEmpty,
        };

    private static CatalogField Num(string sec, string key, string label, int def,
        int min, int max, IReadOnlySet<string>? games = null)
        => new()
        {
            Def = new FieldDef(sec, key, label, FieldKind.Text, def.ToString()),
            GameTypes = games, IsNumber = true, Min = min, Max = max,
        };

    private static CatalogField Cmb(string sec, string key, string label, string def,
        (string Value, string Label)[] options,
        IReadOnlySet<string>? games = null,
        Func<IReadOnlyDictionary<string, string>, bool>? visible = null)
        => new()
        {
            Def = new FieldDef(sec, key, label, FieldKind.Combo, def, false,
                options.Select(o => o.Value).ToArray()),
            GameTypes = games, VisibleWhen = visible, ComboOptions = options,
        };

    private static string? CheckDir(string value, string? projectPath, params string[] items)
    {
        if (string.IsNullOrEmpty(value)) return "Can't be blank";
        var full = Path.IsPathFullyQualified(value) || Path.IsPathRooted(value)
            ? value
            : Path.GetFullPath(Path.Combine(projectPath ?? "", value));
        if (!Directory.Exists(full)) return "Directory does not exist";
        try
        {
            var names = Directory.EnumerateFileSystemEntries(full)
                .Select(e => Path.GetFileName(e).ToLowerInvariant()).ToHashSet();
            foreach (var item in items)
            {
                if (!names.Contains(item.ToLowerInvariant())) return $"Missing: {item}";
            }
        }
        catch
        {
            return "Read failed";
        }
        return null;
    }

    private static Dictionary<string, List<CatalogField>> Build()
    {
        var map = new Dictionary<string, List<CatalogField>>(StringComparer.OrdinalIgnoreCase);
        void Add(string sec, CatalogField f)
        {
            if (!map.TryGetValue(sec, out var l)) map[sec] = l = new List<CatalogField>();
            l.Add(f);
        }
        void AddRange(string sec, List<CatalogField> fields)
        {
            foreach (var f in fields) Add(sec, f);
        }

        // ── vfs ──
        AddRange("vfs", [
            new CatalogField
            {
                Def = new FieldDef("vfs", "amfs", "AMFS Path", FieldKind.Path),
                Picker = FieldPickerKind.Folder,
                Validator = (v, p) => CheckDir(v, p, "ICF1", "ICF2"),
            },
            new CatalogField
            {
                Def = new FieldDef("vfs", "option", "Option Path", FieldKind.Path),
                Picker = FieldPickerKind.Folder,
                Validator = (v, p) => CheckDir(v, p, "A001"),
            },
            Pth("vfs", "appdata", "AppData Path"),
        ]);

        // ── aime（felicaGen/aimeGen 仅 idz，见 aime_section._showCardGen） ──
        AddRange("aime", [
            Tgl("aime", "enable", "Enable Aime Reader"),
            Tgl("aime", "highBaud", "High Baud Rate"),
            Pth("aime", "aimePath", "Aime Card Path", FieldPickerKind.AnyFile),
            Vk("aime", "scan", "Scan Key"),
            Tgl("aime", "felicaGen", "Emulate FeliCa", games: Only("idz")),
            Tgl("aime", "aimeGen", "Emulate Aime", defBool: true, games: Only("idz")),
        ]);

        // ── dns（NetworkSection；preset 下拉平移为 Presets） ──
        AddRange("dns", [
            new CatalogField
            {
                Def = new FieldDef("dns", "default", "Server Address", FieldKind.Text),
                Presets = new Dictionary<string, string>
                {
                    ["Local"] = "127.0.0.1",
                    ["Aqua"] = "aime.my-aqua.net",
                    ["AquaNet"] = "aquadx.hydev.org",
                    ["RinNET"] = "aqua.naominet.live",
                    ["MuNET"] = "play.mumur.net",
                    ["Yuzu-net"] = "aime.yuzunet.cn",
                    ["Custom"] = "",
                },
            },
            Txt("dns", "router", "Router Address", games: Only("idac")),
            Txt("dns", "title", "Title Server URL", games: Only("cxb")),
            Txt("dns", "aimedb", "AimeDB Address", games: Only("chusan")),
        ]);

        // ── netenv ──
        AddRange("netenv", [
            Tgl("netenv", "enable", "Enable NetEnv", defBool: true),
            new CatalogField
            {
                Def = new FieldDef("netenv", "addrSuffix", "IP Suffix", FieldKind.Text, "11"),
                SliderRange = (2, 254),
                EnabledWhen = v => v.GetValueOrDefault("enable") == "1",
            },
        ]);

        // ── keychip（BoardSection） ──
        AddRange("keychip", [
            new CatalogField
            {
                Def = new FieldDef("keychip", "id", "Keychip ID", FieldKind.Text),
                Validator = (v, _) => System.Text.RegularExpressions.Regex.IsMatch(v, @"^A\d{2}[EX]-(01|20)[ABCDEU]\d{8}$")
                    ? null : "Format: A69E-01A88888888",
            },
            new CatalogField
            {
                Def = new FieldDef("keychip", "subnet", "Subnet Mask", FieldKind.Text),
                Validator = (v, _) => System.Text.RegularExpressions.Regex.IsMatch(v, @"^\d{1,3}\.\d{1,3}\.\d{1,3}\.\d{1,3}$")
                    ? null : "Invalid IP",
            },
            Txt("keychip", "platformId", "Platform ID", games: Only("apm3", "ekt", "sekito")),
            Cmb("keychip", "region", "Region", "4",
                [("1", "1: JPN"), ("4", "4: EXP")], games: Only("idac", "tokyo")),
            Txt("keychip", "billingCa", "Billing CA Path", games: Only("cxb")),
            Txt("keychip", "billingPub", "Billing Public Key Path", games: Only("cxb")),
            Num("keychip", "billingType", "Billing Type", 0, 0, 3, games: Only("cxb")),
        ]);

        // ── pcbid ──
        Add("pcbid", new CatalogField
        {
            Def = new FieldDef("pcbid", "serialNo", "PCBID SerialNo", FieldKind.Text),
            Validator = (v, _) => System.Text.RegularExpressions.Regex.IsMatch(v, @"^[A-Z0-9]+$")
                ? null : "Invalid PCBID",
        });

        // ── system（freeplay/dipsw1-3 仅 enable=1 显示；dipsw4/5 Flutter 不渲染但总是写入，
        //    这里以恒不可见字段保留，值照常参与快照与保存） ──
        AddRange("system", [
            Tgl("system", "enable", "Enable System", defBool: true),
            Tgl("system", "freeplay", "Free Play",
                visible: v => v.GetValueOrDefault("enable") == "1"),
            Cmb("system", "dipsw1", "LAN Install", "1",
                [("1", "Server (1)"), ("0", "Client (0)")],
                visible: v => v.GetValueOrDefault("enable") == "1"),
            Cmb("system", "dipsw2", "Monitor", "1",
                [("0", "120 FPS"), ("1", "60 FPS")],
                visible: v => v.GetValueOrDefault("enable") == "1"),
            Cmb("system", "dipsw3", "Cab Type", "1",
                [("0", "SP"), ("1", "CVT")],
                visible: v => v.GetValueOrDefault("enable") == "1"),
            Txt("system", "dipsw4", "dipsw4", "0", visible: _ => false),
            Txt("system", "dipsw5", "dipsw5", "0", visible: _ => false),
        ]);

        // ── gfx ──
        AddRange("gfx", [
            Tgl("gfx", "enable", "Enable Graphics Hook", defBool: true),
            Tgl("gfx", "windowed", "Windowed Mode", defBool: true),
            Tgl("gfx", "framed", "Show Window Frame"),
            Tgl("gfx", "dpiAware", "DPI Awareness", defBool: true),
            Num("gfx", "monitor", "Target Monitor (0=Primary)", 0, 0, 16),
        ]);

        // ── vfd / gun ──
        Add("vfd", Tgl("vfd", "enable", "Enable VFD Emulation"));
        Add("gun", Tgl("gun", "enable", "Enable Gun Board (G.SENSE HDZ)"));

        // ── aimeio + 各游戏专属 IO DLL（IoDllCustom 参数化） ──
        Add("aimeio", Pth("aimeio", "path", "AimeIO DLL Path", FieldPickerKind.FileDll));
        foreach (var (sec, label) in new[]
        {
            ("idacio", "IDAC IO DLL"), ("idzio", "IDZ IO DLL"), ("ektio", "EKT IO DLL"),
            ("sekitoio", "Sekito IO DLL"), ("mu3io", "Mu3 IO DLL"), ("mai2io", "Mai2 IO DLL"),
            ("apm3io", "APM3 IO DLL"), ("cxbio", "CXB IO DLL"), ("divaio", "Diva IO DLL"),
            ("fgoio", "FGO IO DLL"), ("kemonoio", "Kemono IO DLL"),
            ("mercuryio", "Mercury IO DLL"), ("swdcio", "SWDC IO DLL"),
            ("tokyoio", "Tokyo IO DLL"), ("y3io", "Y3 IO DLL"), ("hodzeroio", "HODZERO IO DLL"),
        })
        {
            Add(sec, Pth(sec, "path", label, FieldPickerKind.FileDll));
        }

        // ── chuniio（__dual 为页面状态伪字段：Single/Dual DLL 切换，不入 ini） ──
        AddRange("chuniio", [
            Tgl("chuniio", "__dual", "Dual DLL Mode"),
            Pth("chuniio", "path", "chuniio DLL Path", FieldPickerKind.FileDll,
                visible: v => v.GetValueOrDefault("__dual") != "1",
                save: v => v.GetValueOrDefault("__dual") != "1"),
            Pth("chuniio", "path32", "x86 DLL Path", FieldPickerKind.FileDll,
                visible: v => v.GetValueOrDefault("__dual") == "1",
                save: v => v.GetValueOrDefault("__dual") == "1"),
            Pth("chuniio", "path64", "x64 DLL Path", FieldPickerKind.FileDll,
                visible: v => v.GetValueOrDefault("__dual") == "1",
                save: v => v.GetValueOrDefault("__dual") == "1"),
        ]);

        // ── LED 板卡开关 ──
        foreach (var board in new[] { "led15093", "led15070", "led15083", "led15094" })
        {
            Add(board, Tgl(board, "enable", "LED Board Emulation"));
        }
        Add("led15093", Num("led15093", "portNo1", "Port Number 1", 17, 1, 255,
            games: Only("apm3", "fgo")));

        // ── led（LedOutputSection；enable 仅 cxb 的板卡形式） ──
        AddRange("led", [
            Tgl("led", "enable", "LED Board Emulation", games: Only("cxb")),
            Tgl("led", "cabLedOutputPipe", "Billboard Pipe Output"),
            Tgl("led", "cabLedOutputSerial", "Billboard Serial Output"),
            Tgl("led", "controllerLedOutputPipe", "Controller Pipe Output"),
            Tgl("led", "controllerLedOutputSerial", "Controller Serial Output"),
            Tgl("led", "controllerLedOutputOpeNITHM", "Use OpeNITHM Protocol"),
            Txt("led", "serialPort", "Serial Port", "COM5"),
            Txt("led", "serialBaud", "Baud Rate", "921600"),
        ]);

        // ── io3（键集随 gameType；idz/diva 无预设走默认三键 + mode） ──
        // 每组键用 GameTypes 限制，GetFields 按种类过滤后与 Flutter _keySets 一致；
        // 默认三键（test/service/coin）对 chusan/chuni/carol/idz/diva 等兜底种类生效。
        AddRange("io3", [
            Vk("io3", "test", "TEST", omitEmpty: true,
                games: Only("chusan", "chuni", "carol", "idz", "diva", "kemono")),
            Vk("io3", "service", "SERVICE", omitEmpty: true,
                games: Only("chusan", "chuni", "carol", "idz", "diva", "kemono")),
            Vk("io3", "coin", "COIN", omitEmpty: true,
                games: Only("chusan", "chuni", "carol", "idz", "diva", "kemono")),
            Vk("io3", "ir", "IR", omitEmpty: true, games: Only("chusan", "chuni")),
            Vk("io3", "left", "LEFT", omitEmpty: true, games: Only("kemono")),
            Vk("io3", "right", "RIGHT", omitEmpty: true, games: Only("kemono")),
            Vk("io3", "up", "UP", omitEmpty: true, games: Only("kemono")),
            Vk("io3", "down", "DOWN", omitEmpty: true, games: Only("kemono")),
            Vk("io3", "red", "RED", omitEmpty: true, games: Only("kemono")),
            Vk("io3", "green", "GREEN", omitEmpty: true, games: Only("kemono")),
            Vk("io3", "blue", "BLUE", omitEmpty: true, games: Only("kemono")),
            Vk("io3", "start", "START", omitEmpty: true, games: Only("kemono")),
            Cmb("io3", "mode", "Input Mode", "keyboard",
                [("keyboard", "keyboard"), ("xinput", "xinput"), ("dinput", "dinput")],
                games: Only("idz", "diva")),
            Num("io3", "restrict", "Steering Restrict (max 128)", 128, 0, 128, games: Only("idz")),
        ]);

        // ── io4 ──
        AddRange("io4", [
            Vk("io4", "test", "TEST"),
            Vk("io4", "service", "SERVICE"),
            Vk("io4", "coin", "COIN"),
            Tgl("io4", "mouse", "Mouse Lever Emulation", games: Only("mu3")),
            Cmb("io4", "mode", "Input Mode", "keyboard",
                [("keyboard", "keyboard"), ("xinput", "xinput"), ("dinput", "dinput")],
                games: Only("idac", "ekt", "sekito", "swdc", "tokyo")),
            Vk("io4", "sw1", "SW1", games: Only("ekt", "sekito")),
            Vk("io4", "sw2", "SW2", games: Only("ekt", "sekito")),
            Num("io4", "restrict", "Steering Restrict (max 128)", 128, 0, 128,
                games: Only("idac", "swdc", "tokyo")),
            Tgl("io4", "foreground", "Foreground Window", games: Only("mercury")),
            Vk("io4", "volup", "VOL UP", games: Only("mercury")),
            Vk("io4", "voldown", "VOL DOWN", games: Only("mercury")),
        ]);
        foreach (var k in new[]
        {
            "left1", "left2", "left3", "leftSide", "rightSide",
            "right1", "right2", "right3", "leftMenu", "rightMenu",
        })
        {
            Add("io4", Vk("io4", k, k.ToUpperInvariant(), games: Only("mu3")));
        }

        // ── io2 ──
        AddRange("io2", [
            Vk("io2", "test", "TEST"),
            Vk("io2", "service", "SERVICE"),
            Vk("io2", "coin", "COIN"),
        ]);

        // ── keyboard（preset 表与 Flutter _presets 一字不差；satellite 在 Flutter 中
        //    无 gameType 命中（ekt/sekito 走 terminal），保留条目但 GameTypes 为空集） ──
        void Preset(IReadOnlySet<string>? games, params (string Key, string Label)[] rows)
        {
            foreach (var (k, label) in rows)
            {
                if (k == "speed_modifier")
                    Add("keyboard", Txt("keyboard", k, label, games: games));
                else
                    Add("keyboard", Vk("keyboard", k, label, games: games));
            }
        }
        Preset(Only("ekt", "sekito"),
            ("cancel", "Cancel"), ("decide", "Decide"), ("up", "Up"), ("down", "Down"),
            ("left", "Left"), ("right", "Right"), ("reserve", "Reserve"),
            ("left_2", "Left 2"), ("right_2", "Right 2"));
        Preset(new HashSet<string>(),
            ("menu", "Menu"), ("start", "Start"), ("stratagem", "Stratagem"),
            ("stratagem_lock", "Stratagem Lock"), ("hougu", "Hougu"), ("ryuuha", "Ryuuha"),
            ("tenkey_0", "Tenkey 0"), ("tenkey_1", "Tenkey 1"), ("tenkey_2", "Tenkey 2"),
            ("tenkey_3", "Tenkey 3"), ("tenkey_4", "Tenkey 4"), ("tenkey_5", "Tenkey 5"),
            ("tenkey_6", "Tenkey 6"), ("tenkey_7", "Tenkey 7"), ("tenkey_8", "Tenkey 8"),
            ("tenkey_9", "Tenkey 9"), ("tenkey_clear", "Tenkey Clear"),
            ("tenkey_enter", "Tenkey Enter"), ("vol_up", "Volume Up"), ("vol_down", "Volume Down"),
            ("trackball_up", "Trackball Up"), ("trackball_right", "Trackball Right"),
            ("trackball_down", "Trackball Down"), ("trackball_left", "Trackball Left"),
            ("speed_modifier", "Speed Modifier"));
        Preset(Only("apm3"),
            ("start", "Start"), ("home", "Home"), ("up", "Up"), ("right", "Right"),
            ("down", "Down"), ("left", "Left"), ("button1", "Button 1"), ("button2", "Button 2"),
            ("button3", "Button 3"), ("button4", "Button 4"), ("button5", "Button 5"),
            ("button6", "Button 6"), ("button7", "Button 7"), ("button8", "Button 8"));
        Preset(Only("fgo"),
            ("up", "Up"), ("down", "Down"), ("left", "Left"), ("right", "Right"),
            ("dash", "Dash"), ("target", "Target"), ("attack", "Attack"), ("np", "NP"),
            ("camera", "Camera"));
        Preset(Only("tokyo"),
            ("leftBlue", "Left Blue"), ("centerYellow", "Center Yellow"), ("rightRed", "Right Red"),
            ("footLeft", "Foot Left"), ("footRight", "Foot Right"), ("jump1", "Jump 1"),
            ("jump2", "Jump 2"), ("jump3", "Jump 3"), ("jump4", "Jump 4"), ("jump5", "Jump 5"),
            ("jump6", "Jump 6"), ("jumpAll", "Jump All"));

        // ── xinput ──
        AddRange("xinput", [
            Tgl("xinput", "autoNeutral", "Auto Neutral", defBool: true),
            Tgl("xinput", "singleStickSteering", "Single Stick Steering", defBool: true),
            Tgl("xinput", "linearSteering", "Linear Steering", defBool: true),
            Num("xinput", "leftStickDeadzone", "Left Stick Deadzone", 7849, 0, 32767),
            Num("xinput", "rightStickDeadzone", "Right Stick Deadzone", 8689, 0, 32767),
            Tgl("xinput", "analogStickEnabled", "Analog Stick Enabled", defBool: true,
                games: Only("apm3")),
            Num("xinput", "stickDeadzone", "Stick Deadzone", 7849, 0, 32767, games: Only("fgo")),
        ]);

        // ── dinput ──
        var axes = new[] { "X", "Y", "Z", "RX", "RY", "RZ", "U", "V" }
            .Select(a => (a, a)).ToArray();
        var notApm3 = Except("apm3");
        AddRange("dinput", [
            Txt("dinput", "deviceName", "Wheel Device Name"),
            Txt("dinput", "pedalsName", "Pedals Device Name", games: notApm3),
            Cmb("dinput", "brakeAxis", "Brake Axis", "RZ", axes, games: notApm3),
            Cmb("dinput", "accelAxis", "Accel Axis", "Y", axes, games: notApm3),
            Txt("dinput", "shifterName", "Shifter Device Name", games: Only("idac", "idz")),
        ]);
        // 按钮行：(键, 标签, 默认按钮号, 适用种类) —— 与 _btnDefaults/_btnFields 一致
        var btnRows = new List<(string Key, string Label, int Def, IReadOnlySet<string> Games)>
        {
            ("start", "Start Button", 1, AllExcept()),
            ("viewChg", "View Change", 2, AllExcept()),
        };
        HashSet<string> AllExcept() => new(AllGameTypeIds);
        foreach (var (k, l, d) in new[]
        {
            ("left", "Left", 7), ("right", "Right", 8), ("up", "Up", 4), ("down", "Down", 3),
        })
        {
            btnRows.Add((k, l, d, Only("idac", "idz", "swdc")));
        }
        foreach (var (k, l, d) in new[]
        {
            ("shiftDn", "Shift Down", 6), ("shiftUp", "Shift Up", 5),
            ("gear1", "Gear 1", 13), ("gear2", "Gear 2", 14), ("gear3", "Gear 3", 15),
            ("gear4", "Gear 4", 16), ("gear5", "Gear 5", 17), ("gear6", "Gear 6", 18),
        })
        {
            btnRows.Add((k, l, d, Only("idac", "idz")));
        }
        btnRows.Add(("paddleLeft", "Paddle Left", 6, Only("swdc")));
        btnRows.Add(("paddleRight", "Paddle Right", 5, Only("swdc")));
        foreach (var (k, l, d) in new[]
        {
            ("wheelRed", "Wheel Red", 7), ("wheelBlue", "Wheel Blue", 8),
            ("wheelYellow", "Wheel Yellow", 9), ("wheelGreen", "Wheel Green", 10),
        })
        {
            btnRows.Add((k, l, d, Only("swdc")));
        }
        btnRows.Add(("home", "Home Button", 10, Only("apm3")));
        foreach (var (k, l, d) in new[]
        {
            ("button1", "Button 1", 1), ("button2", "Button 2", 4), ("button3", "Button 3", 6),
            ("button4", "Button 4", 5), ("button5", "Button 5", 2), ("button6", "Button 6", 3),
            ("button7", "Button 7", 8), ("button8", "Button 8", 7),
        })
        {
            btnRows.Add((k, l, d, Only("apm3")));
        }
        foreach (var (k, l, d, g) in btnRows)
        {
            Add("dinput", Num("dinput", k, l, d, 0, 32767, games: g));
        }
        AddRange("dinput", [
            Tgl("dinput", "reverseAccelAxis", "Reverse Accel Axis", games: notApm3),
            Tgl("dinput", "reverseBrakeAxis", "Reverse Brake Axis", games: notApm3),
            Num("dinput", "constantForceStrength", "Constant Force %", 100, 0, 32767, games: notApm3),
            Num("dinput", "damperStrength", "Damper %", 100, 0, 32767, games: notApm3),
            Num("dinput", "rumbleStrength", "Rumble %", 100, 0, 32767, games: notApm3),
            Num("dinput", "rumbleDuration", "Rumble Duration Factor", 1000, 0, 32767, games: notApm3),
            Num("dinput", "baseDamperFraction", "Base Damper", 20, 0, 32767, games: notApm3),
            Num("dinput", "deadband", "Deadband (x0.1%)", 20, 0, 32767, games: notApm3),
        ]);

        // ── slider（__keyboardBind 伪字段；cell1-8 通用、cell9-32 仅 chusan/chuni） ──
        AddRange("slider", [
            Tgl("slider", "enable", "Slider Emulation"),
            Tgl("slider", "__keyboardBind", "Keyboard Bind"),
        ]);
        for (var i = 1; i <= 32; i++)
        {
            var games = i <= 8 ? Only("chusan", "chuni", "diva") : Only("chusan", "chuni");
            Add("slider", GridVk("slider", $"cell{i}", $"Cell {i}", games: games,
                visible: v => v.GetValueOrDefault("__keyboardBind") == "1",
                save: v => v.GetValueOrDefault("__keyboardBind") == "1"));
        }

        // ── ir ──
        for (var i = 1; i <= 6; i++)
        {
            Add("ir", Vk("ir", $"ir{i}", $"AIR {i}"));
        }

        // ── gpio ──
        AddRange("gpio", [
            Tgl("gpio", "dipsw1", "DIP Switch 1", defBool: true),
            Vk("gpio", "test", "TEST", games: Only("kemono")),
            Vk("gpio", "service", "SERVICE", games: Only("kemono")),
        ]);

        // ── printer ──
        AddRange("printer", [
            Tgl("printer", "enable", "Enable Printer Emulation", defBool: true),
            Txt("printer", "serial_no", "Serial Number", "\"5A-A123\""),
            Txt("printer", "printerOutPath", "Output Path", @"DEVICE\print"),
            Num("printer", "waitTime", "Wait Time (ms)", 20000, 0, 600000, games: Only("kemono")),
            Tgl("printer", "rotate180", "Rotate 180°", games: Only("fgo", "sekito")),
        ]);

        // ── touch ──
        AddRange("touch", [
            Tgl("touch", "enable", "Enable Touch Screen", defBool: true, games: Except("mai2")),
            Tgl("touch", "remap", "Remap Touch Input", defBool: true, games: Except("mai2")),
            Tgl("touch", "cursor", "Show Cursor", defBool: true, games: Except("mai2")),
            Tgl("touch", "p1Enable", "Player 1 Touch", defBool: true, games: Only("mai2")),
            Tgl("touch", "p2Enable", "Player 2 Touch", defBool: true, games: Only("mai2")),
            Tgl("touch", "p1DebugInput", "P1 Debug Input", games: Only("mai2"),
                save: v => v.GetValueOrDefault("p1DebugInput") == "1"),
            Tgl("touch", "p2DebugInput", "P2 Debug Input", games: Only("mai2"),
                save: v => v.GetValueOrDefault("p2DebugInput") == "1"),
        ]);
        foreach (var p in new[] { "p1", "p2" })
        {
            foreach (var row in new[] { "A", "B", "C", "D", "E" })
            {
                for (var c = 1; c <= 8; c++)
                {
                    var key = $"{p}Touch{row}{c}";
                    Add("touch", GridVk("touch", key,
                        $"{p.ToUpperInvariant()} Touch {row}{c}", games: Only("mai2")));
                }
            }
        }

        // ── button（mai2） ──
        Add("button", Tgl("button", "enable", "Enable Custom Buttons", defBool: true));
        foreach (var p in new[] { "p1", "p2" })
        {
            for (var i = 1; i <= 9; i++)
            {
                Add("button", Vk("button", $"{p}Btn{i}",
                    $"{(p == "p1" ? "Player 1" : "Player 2")} Btn {i}{(i == 9 ? " (Select)" : "")}"));
            }
        }

        // ── aime2 ──
        AddRange("aime2", [
            Tgl("aime2", "enable", "Enable 2nd Reader"),
            Txt("aime2", "aimePath", "Card Path (Reader 2)"),
            Vk("aime2", "scan", "Scan Key (Reader 2)"),
        ]);

        // ── eeprom / sram ──
        Add("eeprom", Txt("eeprom", "path", "EEPROM File Path"));
        Add("sram", Txt("sram", "path", "SRAM File Path"));

        // ── unity ──
        AddRange("unity", [
            Tgl("unity", "enable", "Enable Unity Hook", defBool: true),
            Txt("unity", "targetAssembly", "Target Assembly DLL"),
        ]);

        // ── revio ──
        Add("revio", Tgl("revio", "enable", "Enable REV Input", defBool: true));
        foreach (var k in new[] { "test", "service", "coin", "up", "down", "cancel" })
        {
            Add("revio", Vk("revio", k, k.ToUpperInvariant()));
        }

        // ── y3ws ──
        AddRange("y3ws", [
            Tgl("y3ws", "enable", "Enable Y3 Web Server", defBool: true),
            Num("y3ws", "port", "Port", 3594, 1, 65535),
            Txt("y3ws", "gameId", "Game ID", games: Only("sekito")),
        ]);

        // ── ftdi / mount ──
        AddRange("ftdi", [
            Tgl("ftdi", "enable", "Enable FTDI UART", defBool: true),
            Num("ftdi", "portNo", "Port Number", 17, 1, 255),
        ]);
        AddRange("mount", [
            Tgl("mount", "enable", "Enable Mount Emulation", defBool: true),
            Num("mount", "delay", "Delay", 1, 0, 60),
        ]);

        // ── ds ──
        Add("ds", Cmb("ds", "region", "Region", "4", [("1", "1: JPN"), ("4", "4: EXP")]));

        // ── buttons（diva） ──
        for (var i = 1; i <= 5; i++)
        {
            Add("buttons", Vk("buttons", $"key{i}", $"KEY {i}"));
        }

        // ── 仅 enable 的小 section（_EnableSectionState 子类，默认回落 1） ──
        foreach (var (sec, label) in new[]
        {
            ("ffb", "Enable Force Feedback"),
            ("indrun", "Enable IndRun Hooks"),
            ("flatPanelReader", "Enable Flat Panel Reader"),
            ("deckReader", "Enable Deck Reader"),
            ("elizabeth", "Enable Elizabeth Unit"),
            ("zinput", "Enable Z-Input"),
            ("video", "Enable Video Output"),
        })
        {
            Add(sec, Tgl(sec, "enable", label, defBool: true));
        }

        return map;
    }
}
