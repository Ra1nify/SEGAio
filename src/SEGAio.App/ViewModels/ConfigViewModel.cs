using System.Collections.ObjectModel;
using System.IO.Compression;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Dispatching;
using SEGAio.Controls;
using SEGAio.Core.Ini;
using SEGAio.Core.Services;
using SEGAio.Models;
using SEGAio.Pages;

namespace SEGAio.ViewModels;

public sealed record VarietyChoice(string Id, string Label, string DetectFile);

public sealed record ProjectMenuLabels(string SilentLabel, string RevealerLabel);

public sealed record ConfigFieldEntry(CatalogField Field, FieldState State);

public sealed record ConfigSectionModel(string Name, IReadOnlyList<ConfigFieldEntry> Fields);

/// <summary>
/// </summary>
public sealed class ConfigViewModel : ObservableObject, IDisposable
{
    private readonly ProjectStore _store;
    private readonly string _dataDir;
    private readonly DispatcherQueue _dispatcher;
    private bool _subscribed;
    private bool _disposed;

    private bool _isDetailOpen;
    private bool _isDirty;
    private bool _isSaving;
    private bool _isRsDownloading;
    private int _rsDownloadProgress;
    private string _searchKeyword = "";
    private string _detailTitle = "";
    private string _bottomPathText = "";
    private string _bottomRightText = "";

    private readonly Dictionary<string, Dictionary<string, FieldState>> _states = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<ConfigFieldEntry>> _fieldsBySection = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, Dictionary<string, string>> _baseline = new(StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, List<string>> _deviceFiles = new(StringComparer.OrdinalIgnoreCase);

    public ConfigViewModel(ProjectStore store, string dataDir, DispatcherQueue dispatcher)
    {
        _store = store;
        _dataDir = dataDir;
        _dispatcher = dispatcher;
        VarietyChoices = BuildVarietyChoices();
    }

    public string DataDir => _dataDir;

    public ObservableCollection<Project> Projects { get; } = new();

    public bool IsEmpty => Projects.Count == 0;

    public IReadOnlyList<VarietyChoice> VarietyChoices { get; }

    public bool IsDetailOpen
    {
        get => _isDetailOpen;
        private set => SetProperty(ref _isDetailOpen, value);
    }

    public bool IsDirty
    {
        get => _isDirty;
        private set => SetProperty(ref _isDirty, value);
    }

    public bool IsSaving
    {
        get => _isSaving;
        private set => SetProperty(ref _isSaving, value);
    }

    public string SearchKeyword
    {
        get => _searchKeyword;
        set => SetProperty(ref _searchKeyword, value ?? "");
    }

    public Project? SelectedProject { get; private set; }

    public string? TestVariety { get; private set; }

    public string DetailPath { get; private set; } = "";

    public string GameTypeId { get; private set; } = "";

    public bool DetailIsTest { get; private set; }

    public bool IsGlobalRelative { get; private set; }

    public string? ExportPath { get; private set; }

    public string DetailTitle
    {
        get => _detailTitle;
        private set => SetProperty(ref _detailTitle, value);
    }

    public string BottomPathText
    {
        get => _bottomPathText;
        private set => SetProperty(ref _bottomPathText, value);
    }

    public string BottomRightText
    {
        get => _bottomRightText;
        private set => SetProperty(ref _bottomRightText, value);
    }

    public IReadOnlyList<ConfigSectionModel> Sections { get; private set; } = [];

    public bool HasChuniioPanel { get; private set; }

    public FieldRowContext RowContext => new()
    {
        ProjectPath = DetailPath,
        IsGlobalRelative = IsGlobalRelative,
    };

    public bool IsRsDownloading
    {
        get => _isRsDownloading;
        private set => SetProperty(ref _isRsDownloading, value);
    }

    public int RsDownloadProgress
    {
        get => _rsDownloadProgress;
        private set => SetProperty(ref _rsDownloadProgress, value);
    }

    public string? RsVersion { get; private set; }

    public IReadOnlyList<string> RsDeviceLabels { get; private set; } = [];

    public string RsVersionText => RsVersion is null
        ? "未下载"
        : RsVersion.StartsWith('v') ? $"当前 {RsVersion}" : $"当前 v{RsVersion}";

    public event Action<string, string, bool>? FeedbackRequested;

    public event Action? FieldValuesChanged;

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_subscribed)
        {
            _store.Changed -= OnStoreChanged;
            _subscribed = false;
        }
    }


    public async Task InitializeAsync()
    {
        if (!_subscribed)
        {
            _store.Changed += OnStoreChanged;
            _subscribed = true;
        }
        try
        {
            await _store.LoadAsync(_dataDir);
        }
        catch
        {
        }
        SyncProjects();
    }

    private void OnStoreChanged(object? sender, EventArgs e)
    {
        RunOnUi(SyncProjects);
    }

    private void SyncProjects()
    {
        var projects = _store.Projects;
        if (!Projects.SequenceEqual(projects))
        {
            Projects.Clear();
            foreach (var project in projects) Projects.Add(project);
        }
        OnPropertyChanged(nameof(IsEmpty));
    }

    private void RunOnUi(Action action)
    {
        if (_dispatcher.HasThreadAccess)
        {
            action();
            return;
        }
        _dispatcher.TryEnqueue(() => action());
    }

    private void RaiseFeedback(string title, string message, bool success = true) =>
        FeedbackRequested?.Invoke(title, message, success);


    public async Task<ProjectMenuLabels> GetProjectMenuLabelsAsync(Project project)
    {
        AppSettings settings;
        try
        {
            settings = await AppSettings.LoadAsync(_dataDir);
        }
        catch
        {
            settings = new AppSettings();
        }

        string SilentLabel() => project.SilentLaunchOverride is null
            ? $"静默启动（全局{(settings.SilentLaunch ? "开" : "关")}）"
            : project.SilentLaunchOverride.Value ? "静默启动（本项目开）" : "静默启动（本项目关）";
        string RevealerLabel() => project.AutoRevealerOverride is null
            ? $"伴随 Revealer（全局{(settings.AutoRevealer ? "开" : "关")}）"
            : project.AutoRevealerOverride.Value ? "伴随 Revealer（本项目开）" : "伴随 Revealer（本项目关）";

        return new ProjectMenuLabels(SilentLabel(), RevealerLabel());
    }

    public async Task DeleteProjectAsync(Project project, bool deleteBoundIni)
    {
        try
        {
            if (deleteBoundIni)
            {
                var iniPath = Path.Combine(project.Path, "segatools.ini");
                if (File.Exists(iniPath)) File.Delete(iniPath);
            }
            await _store.RemoveByIdAsync(_dataDir, project.Id);
            SyncProjects();
        }
        catch (Exception ex)
        {
            RaiseFeedback("Failed", ex.Message, success: false);
        }
    }

    public async Task<bool> ResetProjectAsync(Project project)
    {
        try
        {
            var template = await SegatoolsUpdater.GetTemplateIniAsync(_dataDir, project.Type);
            if (template is null)
                throw new Exception($"Template not found in segatools.zip for {project.Type}");
            Directory.CreateDirectory(project.Path);
            await File.WriteAllTextAsync(Path.Combine(project.Path, "segatools.ini"), template);
            RaiseFeedback("Reset", "segatools.ini has been reset to default template.");
            if (SelectedProject?.Id == project.Id && IsDetailOpen)
            {
                await LoadFieldsAsync();
                return true;
            }
            return false;
        }
        catch (Exception ex)
        {
            RaiseFeedback("Failed", ex.Message, success: false);
            return false;
        }
    }

    public async Task<bool> RunSetupAsync(Project project)
    {
        try
        {
            await ExtractVarietyAsync(project.Type, project.Path, setup: true);
            RaiseFeedback("Setup", "segatools has been overwritten.");
            if (SelectedProject?.Id == project.Id && IsDetailOpen)
            {
                await LoadFieldsAsync();
                return true;
            }
            return false;
        }
        catch (Exception ex)
        {
            RaiseFeedback("Failed", ex.Message, success: false);
            return false;
        }
    }

    public async Task ToggleRelativeAsync(Project project)
    {
        try
        {
            var toRelative = !project.IsGlobalRelative;
            var iniPath = Path.Combine(project.Path, "segatools.ini");
            if (File.Exists(iniPath))
            {
                var ini = await IniReader.LoadAsync(project.Path);
                if (ini is not null)
                {
                    var converted = new Dictionary<string, IReadOnlyDictionary<string, string>>();
                    foreach (var section in ini.Sections)
                    {
                        var values = new Dictionary<string, string>();
                        foreach (var (key, value) in section.Values)
                        {
                            values[key] = ConvertPath(value, project.Path, toRelative);
                        }
                        converted[section.Name] = values;
                    }
                    await IniWriter.SaveAsync(project.Path, converted);
                }
            }
            project.IsGlobalRelative = toRelative;
            await _store.SaveAsync(_dataDir);
            SyncProjects();
        }
        catch (Exception ex)
        {
            RaiseFeedback("Failed", ex.Message, success: false);
        }
    }

    private static string ConvertPath(string value, string projectPath, bool toRelative)
    {
        if (toRelative)
        {
            if (Path.IsPathFullyQualified(value) || Path.IsPathRooted(value))
            {
                try { return Path.GetRelativePath(projectPath, value); }
                catch { return value; }
            }
        }
        else
        {
            if (!Path.IsPathFullyQualified(value) && !Path.IsPathRooted(value) &&
                (value.Contains('\\') || value.Contains('/')))
            {
                try
                {
                    var abs = Path.GetFullPath(Path.Combine(projectPath, value));
                    if (abs != value) return abs;
                }
                catch { }
            }
        }
        return value;
    }

    public async Task ToggleSilentAsync(Project project)
    {
        try
        {
            var settings = await AppSettings.LoadAsync(_dataDir);
            var eff = project.EffectiveSilentLaunch(settings.SilentLaunch);
            project.SilentLaunchOverride = !eff;
            await _store.SaveAsync(_dataDir);
            SyncProjects();
        }
        catch (Exception ex) { RaiseFeedback("Failed", ex.Message, success: false); }
    }

    public async Task ToggleAutoRevealerAsync(Project project)
    {
        try
        {
            var settings = await AppSettings.LoadAsync(_dataDir);
            var eff = project.EffectiveAutoRevealer(settings.AutoRevealer);
            project.AutoRevealerOverride = !eff;
            await _store.SaveAsync(_dataDir);
            SyncProjects();
        }
        catch (Exception ex) { RaiseFeedback("Failed", ex.Message, success: false); }
    }


    public async Task OpenProjectAsync(Project project)
    {
        SelectedProject = project;
        TestVariety = null;
        ExportPath = null;
        DetailIsTest = false;
        DetailPath = project.Path;
        GameTypeId = project.Type;
        IsGlobalRelative = project.IsGlobalRelative;
        DetailTitle = project.Name;
        BottomPathText = project.Path;
        BottomRightText = $"Created at : {project.CreatedAt}";
        SearchKeyword = "";
        IsDetailOpen = true;
        await LoadFieldsAsync();
    }

    public async Task OpenTestAsync(string type)
    {
        var testRoot = Path.Combine(_dataDir, "test");
        var workDir = Path.Combine(testRoot, type);
        var workIni = Path.Combine(workDir, "segatools.ini");
        var exportPath = TestExportPath(type);
        Directory.CreateDirectory(workDir);
        if (File.Exists(exportPath))
        {
            File.Copy(exportPath, workIni, overwrite: true);
        }
        else if (!File.Exists(workIni))
        {
            var template = await SegatoolsUpdater.GetTemplateIniAsync(_dataDir, type);
            await File.WriteAllTextAsync(workIni, template ?? "[vfs]\namfs=\noption=\nappdata=\n");
        }

        var label = GameTypes.FindById(type)?.Label ?? type;
        SelectedProject = null;
        TestVariety = type;
        ExportPath = exportPath;
        DetailIsTest = true;
        DetailPath = workDir;
        GameTypeId = type;
        IsGlobalRelative = false;
        DetailTitle = $"TEST · {label}";
        BottomPathText = exportPath;
        BottomRightText = $"Save exports to {type.ToUpperInvariant()}_TEST.ini";
        SearchKeyword = "";
        IsDetailOpen = true;
        await LoadFieldsAsync();
    }

    public string TestExportPath(string type) =>
        Path.Combine(_dataDir, "test", $"{type}_TEST.ini");

    public void CloseDetail()
    {
        SelectedProject = null;
        TestVariety = null;
        DetailIsTest = false;
        _baseline = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        SearchKeyword = "";
        IsDetailOpen = false;
        RefreshDirtyState();
    }

    /// <summary>
    /// </summary>
    public async Task LoadFieldsAsync()
    {
        _building = true;
        try
        {
            _states.Clear();
            _fieldsBySection.Clear();
            _deviceFiles.Clear();

            var hasChuniioPanel = false;
            var ini = await IniReader.LoadAsync(DetailPath);

            var sections = new List<ConfigSectionModel>();
            foreach (var section in ResolveSectionNames(GameTypeId))
            {
                var fields = new List<CatalogField>(ConfigSectionCatalog.GetFields(section, GameTypeId));

                var secIniForExtra = ini?.Section(section);
                if (section == "keyboard" && secIniForExtra is not null)
                {
                    var known = new HashSet<string>(fields.Select(f => f.Def.Key), StringComparer.OrdinalIgnoreCase);
                    foreach (var key in secIniForExtra.Values.Keys)
                    {
                        if (known.Contains(key)) continue;
                        fields.Add(key == "speed_modifier"
                            ? new CatalogField { Def = new FieldDef(section, key, key, FieldKind.Text) }
                            : new CatalogField { Def = new FieldDef(section, key, key, FieldKind.Vk) });
                    }
                }
                if (fields.Count == 0) continue;

                var secIni = ini?.Section(section);
                var states = new Dictionary<string, FieldState>(StringComparer.OrdinalIgnoreCase);
                var entries = new List<ConfigFieldEntry>();

                foreach (var field in fields)
                {
                    var state = new FieldState(ResolveInitialValue(field, secIni));
                    states[field.Def.Key] = state;
                    state.Changed += _ => OnFieldValueChanged();
                    entries.Add(new ConfigFieldEntry(field, state));
                }

                if (section == "chuniio") hasChuniioPanel = true;

                _states[section] = states;
                _fieldsBySection[section] = entries;
                sections.Add(new ConfigSectionModel(section, entries));
            }

            Sections = sections;
            HasChuniioPanel = hasChuniioPanel;
            _baseline = Snapshot();
            if (hasChuniioPanel) await ScanChuniioRsAsync();
        }
        finally
        {
            _building = false;
        }
        RefreshDirtyState();
    }

    private bool _building;

    private static string ResolveInitialValue(CatalogField field, IniSection? secIni)
    {
        var key = field.Def.Key;
        if (key == "__dual")
        {
            if (secIni is null) return "0";
            return (!string.IsNullOrEmpty(secIni.RawGet("path32")) ||
                    !string.IsNullOrEmpty(secIni.RawGet("path64"))) ? "1" : "0";
        }
        if (key == "__keyboardBind")
        {
            if (secIni is null) return "0";
            for (var i = 1; i <= 32; i++)
            {
                var v = secIni.RawGet($"cell{i}");
                if (!string.IsNullOrEmpty(v) && v != "0x00") return "1";
            }
            return "0";
        }
        if (secIni is not null)
        {
            var raw = secIni.RawGet(key);
            if (raw is not null) return raw;
        }
        if (field.Def.DefaultValue.Length > 0) return field.Def.DefaultValue;
        if (field.Def.Kind == FieldKind.Toggle) return field.Def.DefaultBool ? "1" : "0";
        return "";
    }

    private void OnFieldValueChanged()
    {
        if (_building) return;
        RefreshDirtyState();
        FieldValuesChanged?.Invoke();
    }

    public IReadOnlyDictionary<string, string> SectionValues(string section)
    {
        var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (_states.TryGetValue(section, out var states))
        {
            foreach (var (key, state) in states) dict[key] = state.Value;
        }
        return dict;
    }

    public bool IsFieldVisible(string section, CatalogField field)
    {
        var values = SectionValues(section);
        var visibleByRule = field.VisibleWhen?.Invoke(values) ?? true;
        var visibleBySearch = SearchKeyword.Length == 0 ||
            field.Def.Label.Contains(SearchKeyword, StringComparison.OrdinalIgnoreCase) ||
            field.Def.Key.Contains(SearchKeyword, StringComparison.OrdinalIgnoreCase);
        return visibleByRule && visibleBySearch;
    }

    public bool IsFieldEnabled(string section, CatalogField field) =>
        field.EnabledWhen?.Invoke(SectionValues(section)) ?? true;

    private Dictionary<string, Dictionary<string, string>> Snapshot()
    {
        var snap = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (section, states) in _states)
        {
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (key, state) in states) dict[key] = state.Value;
            snap[section] = dict;
        }
        return snap;
    }

    private void RefreshDirtyState() =>
        IsDirty = !ConfigEquals(Snapshot(), _baseline);

    private static bool ConfigEquals(
        Dictionary<string, Dictionary<string, string>> a,
        Dictionary<string, Dictionary<string, string>> b)
    {
        if (a.Count != b.Count) return false;
        foreach (var (section, values) in a)
        {
            if (!b.TryGetValue(section, out var other) || other.Count != values.Count) return false;
            foreach (var (key, value) in values)
            {
                if (!other.TryGetValue(key, out var ov) || ov != value) return false;
            }
        }
        return true;
    }

    public bool SectionIsDirty(string section)
    {
        var current = SectionValues(section);
        if (!_baseline.TryGetValue(section, out var baseValues)) return current.Count > 0;
        if (current.Count != baseValues.Count) return true;
        foreach (var (key, value) in current)
        {
            if (!baseValues.TryGetValue(key, out var bv) || bv != value) return true;
        }
        return false;
    }

    private Dictionary<string, IReadOnlyDictionary<string, string>> BuildConfigDict()
    {
        var result = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (section, entries) in _fieldsBySection)
        {
            var values = SectionValues(section);
            var secDict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in entries)
            {
                var key = entry.Field.Def.Key;
                if (key.StartsWith("__", StringComparison.Ordinal)) continue;
                if (entry.Field.SaveWhen is not null && !entry.Field.SaveWhen(values)) continue;
                if (entry.Field.OmitWhenEmpty && string.IsNullOrEmpty(entry.State.Value)) continue;
                secDict[key] = entry.State.Value;
            }
            result[section] = secDict;
        }
        return result;
    }

    /// <summary>
    /// </summary>
    public async Task<bool> SaveCurrentAsync()
    {
        if (IsSaving) return false;
        IsSaving = true;
        try
        {
            var ok = await IniWriter.SaveAsync(DetailPath, BuildConfigDict());
            if (!ok)
            {
                RaiseFeedback("Failed", "保存 segatools.ini 失败", success: false);
                return false;
            }
            if (DetailIsTest && ExportPath is not null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ExportPath)!);
                File.Copy(Path.Combine(DetailPath, "segatools.ini"), ExportPath, overwrite: true);
            }
            _baseline = Snapshot();
            RefreshDirtyState();
            RaiseFeedback(DetailIsTest ? "Exported" : "Saved",
                DetailIsTest ? $"Saved to {ExportPath}" : "Synced");
            return true;
        }
        catch (Exception ex)
        {
            RaiseFeedback(DetailIsTest ? "Export failed" : "Failed", ex.Message, success: false);
            return false;
        }
        finally
        {
            IsSaving = false;
        }
    }


    private FieldState? GetState(string section, string key) =>
        _states.TryGetValue(section, out var states) && states.TryGetValue(key, out var state) ? state : null;

    private string ToStoredPath(string path) => IsGlobalRelative && DetailPath.Length > 0
        ? Path.GetRelativePath(DetailPath, path)
        : Path.GetFullPath(path);

    private bool ChuniioDownloadIsChusan =>
        GetState("chuniio", "__dual")?.Value == "1" ||
        File.Exists(Path.Combine(DetailPath, "chusanApp.exe"));

    public void ApplyChuniioDevice(string label)
    {
        if (!_deviceFiles.TryGetValue(label, out var files) || files.Count == 0) return;
        if (files.Count == 2)
        {
            var x86 = files.FirstOrDefault(f => f.EndsWith("_x86.dll", StringComparison.OrdinalIgnoreCase)) ?? files[0];
            var x64 = files.FirstOrDefault(f => f.EndsWith("_x64.dll", StringComparison.OrdinalIgnoreCase)) ?? files[1];
            GetState("chuniio", "__dual")?.SetValue("1");
            GetState("chuniio", "path32")?.SetValue(ToStoredPath(x86));
            GetState("chuniio", "path64")?.SetValue(ToStoredPath(x64));
        }
        else
        {
            GetState("chuniio", "__dual")?.SetValue("0");
            GetState("chuniio", "path")?.SetValue(ToStoredPath(files[0]));
        }
    }

    public async Task ScanChuniioRsAsync()
    {
        try
        {
            RsVersion = await ChuniioRsUpdater.SavedVersionAsync(_dataDir);
        }
        catch
        {
            RsVersion = null;
        }
        var files = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        if (RsVersion is not null)
        {
            var pairs = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            void AddSingle(string label, string path)
            {
                var key = label;
                if (files.ContainsKey(key) || pairs.ContainsKey(key))
                    key = $"{label}({Path.GetFileName(Path.GetDirectoryName(path))})";
                files[key] = [path];
            }
            foreach (var flavor in new[] { "chusan", "chuni" })
            {
                var flavorDir = Path.Combine(_dataDir, "chuniio-rs", RsVersion, flavor);
                List<string> dlls;
                try { dlls = ChuniioRsUpdater.ListDlls(flavorDir); }
                catch { dlls = []; }
                foreach (var path in dlls)
                {
                    var baseName = Path.GetFileNameWithoutExtension(path);
                    var lower = baseName.ToLowerInvariant();
                    string? arch = null;
                    var device = baseName;
                    if (lower.EndsWith("_x86")) { arch = "x86"; device = baseName[..^4]; }
                    else if (lower.EndsWith("_x64")) { arch = "x64"; device = baseName[..^4]; }
                    if (device.StartsWith("chuniio_", StringComparison.OrdinalIgnoreCase))
                        device = device["chuniio_".Length..];
                    if (arch is not null)
                    {
                        if (!pairs.TryGetValue(device, out var m))
                        {
                            m = new Dictionary<string, string>();
                            pairs[device] = m;
                        }
                        m[arch] = path;
                    }
                    else
                    {
                        AddSingle(device, path);
                    }
                }
            }
            foreach (var (device, m) in pairs)
            {
                var key = device;
                if (files.ContainsKey(key)) key = $"{key}(pair)";
                var list = new List<string>();
                if (m.TryGetValue("x86", out var x86)) list.Add(x86);
                if (m.TryGetValue("x64", out var x64)) list.Add(x64);
                files[key] = list;
            }
        }
        _deviceFiles.Clear();
        foreach (var (k, v) in files) _deviceFiles[k] = v;
        RsDeviceLabels = _deviceFiles.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase).ToList();
        OnPropertyChanged(nameof(RsVersion));
        OnPropertyChanged(nameof(RsVersionText));
        OnPropertyChanged(nameof(RsDeviceLabels));
    }

    public async Task DownloadChuniioRsAsync()
    {
        if (IsRsDownloading) return;
        IsRsDownloading = true;
        RsDownloadProgress = 0;
        try
        {
            var isChusan = ChuniioDownloadIsChusan;
            var asset = await ChuniioRsUpdater.FetchLatestAsync(isChusan);
            if (asset is null)
                throw new Exception($"未找到 chuniio-rs {(isChusan ? "chusan" : "chuni")} 资产");
            var progress = new DispatcherProgress(_dispatcher, pct => RsDownloadProgress = pct);
            await ChuniioRsUpdater.DownloadAndExtractAsync(asset, _dataDir, isChusan, progress);
            await ScanChuniioRsAsync();
            RaiseFeedback("chuniio-rs", $"下载完成 {RsVersion ?? asset.Tag}");
        }
        catch (Exception ex)
        {
            RaiseFeedback("下载失败", ex.Message, success: false);
        }
        finally
        {
            IsRsDownloading = false;
        }
    }

    private sealed class DispatcherProgress(DispatcherQueue dispatcher, Action<int> report) : IProgress<int>
    {
        public void Report(int value)
        {
            if (dispatcher.HasThreadAccess)
            {
                report(value);
                return;
            }
            dispatcher.TryEnqueue(() => report(value));
        }
    }


    private static IReadOnlyList<string> ResolveSectionNames(string gameTypeId)
    {
        var gt = GameTypes.FindById(gameTypeId);
        if (gt is not null && gt.Sections.Count > 0)
            return gt.Sections.Select(s => s.Name).ToArray();
        return FallbackSections.GetValueOrDefault(gameTypeId.ToLowerInvariant(), [])
            .OrderBy(s => s, StringComparer.Ordinal).ToArray();
    }

    private static readonly Dictionary<string, string[]> FallbackSections = new()
    {
        ["chusan"] = ["vfs", "aime", "vfd", "dns", "netenv", "keychip", "pcbid", "system", "gfx", "led15093", "led", "aimeio", "chuniio", "io3", "ir", "slider"],
        ["mai2"] = ["vfs", "aime", "vfd", "dns", "netenv", "keychip", "pcbid", "system", "led15070", "unity", "aimeio", "mai2io", "io4", "button", "touch"],
        ["mu3"] = ["vfs", "aime", "vfd", "dns", "netenv", "keychip", "pcbid", "system", "gfx", "unity", "led15093", "led", "aimeio", "mu3io", "io4"],
        ["chuni"] = ["vfs", "aime", "dns", "netenv", "keychip", "pcbid", "gfx", "led15093", "led", "aimeio", "chuniio", "io3", "ir", "slider"],
        ["idac"] = ["vfs", "aime", "dns", "netenv", "keychip", "pcbid", "system", "ffb", "led15070", "indrun", "aimeio", "idacio", "io4", "xinput", "dinput"],
        ["idz"] = ["vfs", "aime", "dns", "netenv", "keychip", "pcbid", "ds", "gpio", "ffb", "led15070", "gfx", "aimeio", "idzio", "io3", "xinput", "dinput"],
        ["ekt"] = ["vfs", "aime", "dns", "netenv", "keychip", "system", "unity", "gfx", "printer", "flatPanelReader", "y3ws", "led15093", "aimeio", "ektio", "y3io", "io4", "keyboard"],
        ["sekito"] = ["vfs", "aime", "aime2", "dns", "netenv", "keychip", "pcbid", "gpio", "eeprom", "sram", "printer", "gfx", "flatPanelReader", "y3ws", "led15093", "aimeio", "sekitoio", "y3io", "io4", "keyboard"],
        ["diva"] = ["vfs", "aime", "dns", "netenv", "gpio", "keychip", "pcbid", "touch", "gfx", "printer", "aimeio", "divaio", "io3", "slider", "buttons", "keyboard", "xinput", "dinput"],
        ["apm3"] = ["vfs", "aime", "vfd", "led15093", "dns", "netenv", "keychip", "pcbid", "system", "touch", "unity", "mount", "video", "aimeio", "apm3io", "io4", "keyboard", "xinput", "dinput"],
        ["carol"] = ["vfs", "aime", "dns", "netenv", "gpio", "keychip", "pcbid", "gfx", "aimeio", "io3"],
        ["cm"] = ["vfs", "aime", "vfd", "dns", "netenv", "keychip", "pcbid", "system", "touch", "unity", "printer", "aimeio", "io4"],
        ["cxb"] = ["vfs", "aime", "led", "dns", "netenv", "keychip", "pcbid", "eeprom", "sram", "gfx", "aimeio", "cxbio", "revio"],
        ["fgo"] = ["vfs", "aime", "vfd", "deckReader", "ftdi", "led15093", "dns", "netenv", "keychip", "pcbid", "system", "gfx", "touch", "printer", "aimeio", "fgoio", "io4", "xinput", "keyboard"],
        ["kemono"] = ["vfs", "aime", "vfd", "dns", "netenv", "keychip", "pcbid", "gpio", "unity", "printer", "led15093", "aimeio", "kemonoio", "io3"],
        ["mercury"] = ["vfs", "aime", "vfd", "dns", "netenv", "keychip", "pcbid", "system", "gfx", "touch", "elizabeth", "aimeio", "mercuryio", "io4"],
        ["swdc"] = ["vfs", "aime", "vfd", "dns", "netenv", "keychip", "pcbid", "system", "ffb", "aimeio", "swdcio", "io4", "xinput", "dinput"],
        ["tokyo"] = ["vfs", "dns", "netenv", "keychip", "pcbid", "system", "led15093", "zinput", "aimeio", "tokyoio", "io4", "keyboard"],
        ["hodzero"] = ["vfs", "aime", "vfd", "dns", "netenv", "keychip", "pcbid", "system", "gun", "led15070", "aimeio", "hodzeroio", "io4", "xinput", "keyboard"],
    };


    private static List<VarietyChoice> BuildVarietyChoices()
    {
        if (GameTypes.All.Count > 0)
        {
            return GameTypes.SortedByLabel
                .Select(gt => new VarietyChoice(gt.Id, gt.Label, gt.DetectFile)).ToList();
        }
        return
        [
            new("apm3", "APM3", "apm3hook.dll"), new("carol", "Carol", "carolhook.dll"),
            new("chuni", "Chuni", "chunihook.dll"), new("chusan", "Chusan", "chusanApp.exe"),
            new("cm", "CM", "cmhook.dll"), new("cxb", "CXB", "cxbhook.dll"),
            new("diva", "Diva", "divahook.dll"), new("ekt", "EKT", "ekthook.dll"),
            new("fgo", "FGO", "fgohook.dll"), new("hodzero", "Hodzero", "hodzerohook.dll"),
            new("idac", "IDAC", "idachook.dll"), new("idz", "IDZ", "idzhook.dll"),
            new("kemono", "Kemono", "kemonohook.dll"), new("mai2", "Mai2", "mai2hook.dll"),
            new("mercury", "Mercury", "mercuryhook.dll"), new("mu3", "Mu3", "mu3hook.dll"),
            new("sekito", "Sekito", "sekitohook.dll"), new("swdc", "SWDC", "swdchook.dll"),
            new("tokyo", "Tokyo", "tokyohook.dll"),
        ];
    }

    public List<string> DetectTypes(string dirPath) => DetectTypes(dirPath, VarietyChoices);

    public static List<string> DetectTypes(string dirPath, IReadOnlyList<VarietyChoice> choices)
    {
        var results = new List<string>();
        try
        {
            if (!Directory.Exists(dirPath)) return results;
            var files = new HashSet<string>(
                Directory.EnumerateFileSystemEntries(dirPath).Select(p => Path.GetFileName(p)));
            foreach (var choice in choices)
            {
                if (files.Contains(choice.DetectFile)) results.Add(choice.Id);
            }
        }
        catch { }
        return results;
    }

    public async Task<bool> HasSegatoolsAsync()
    {
        var settings = await AppSettings.LoadAsync(_dataDir);
        return !string.IsNullOrEmpty(settings.SegatoolsVersion);
    }

    public Task<string?> DownloadSegatoolsAsync(IProgress<int>? progress) =>
        SegatoolsUpdater.OnlineUpdateAsync(_dataDir, progress);

    public async Task EnsureSegatoolsIniAsync(string targetPath, string type)
    {
        var iniPath = Path.Combine(targetPath, "segatools.ini");
        if (File.Exists(iniPath)) return;
        var template = await SegatoolsUpdater.GetTemplateIniAsync(_dataDir, type);
        if (template is null) throw new Exception("Template not found in segatools.zip");
        Directory.CreateDirectory(Path.GetDirectoryName(iniPath)!);
        await File.WriteAllTextAsync(iniPath, template);
    }

    public async Task<Project> AddProjectAsync(string name, string path, string type)
    {
        var project = new Project
        {
            Id = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString(),
            Name = name,
            Path = path,
            Type = type,
            CreatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
            SortIndex = _store.Projects.Count,
            ErrState = 0,
        };
        await _store.AddAsync(_dataDir, project);
        SyncProjects();
        return project;
    }

    public async Task ExtractVarietyAsync(string variety, string targetPath, bool setup = true)
    {
        var zipPath = Path.Combine(_dataDir, "segatools.zip");
        using var outer = ZipFile.OpenRead(zipPath);
        var innerEntry = outer.Entries.FirstOrDefault(e => e.FullName == $"{variety}.zip" && e.Name.Length > 0)
            ?? throw new Exception($"Invalid zip: {variety}.zip missing in segatools.zip");
        byte[] innerBytes;
        using (var entryStream = innerEntry.Open())
        using (var ms = new MemoryStream())
        {
            await entryStream.CopyToAsync(ms);
            innerBytes = ms.ToArray();
        }

        Directory.CreateDirectory(targetPath);
        var destRoot = Path.GetFullPath(targetPath);
        using var ms2 = new MemoryStream(innerBytes);
        using var inner = new ZipArchive(ms2, ZipArchiveMode.Read);
        foreach (var entry in inner.Entries)
        {
            if (entry.Name.Length == 0) continue;
            var outFile = Path.GetFullPath(Path.Combine(
                destRoot, entry.FullName.Replace('/', Path.DirectorySeparatorChar)));
            if (!outFile.StartsWith(destRoot, StringComparison.OrdinalIgnoreCase)) continue;
            if (!setup && File.Exists(outFile)) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(outFile)!);
            await using var entryStream = entry.Open();
            await using var outStream = new FileStream(
                outFile, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);
            await entryStream.CopyToAsync(outStream);
        }
    }
}
