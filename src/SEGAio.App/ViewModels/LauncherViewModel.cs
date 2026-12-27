using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using SEGAio.Core.Services;
using SEGAio.Models;
using SEGAio.Services;

namespace SEGAio.ViewModels;

public sealed record LaunchConfirmRequest(Project Project, string BatPath, bool EffectiveAutoRevealer, bool EffectiveSilentLaunch);

public sealed record LaunchConfirmResult(bool Auto, bool Silent);

/// <summary>
/// </summary>
public sealed partial class LauncherViewModel : ObservableObject, IDisposable
{
    private const int MaxLogLines = 500;

    private readonly ProjectStore _store;
    private readonly RevealerViewModel _revealer;
    private readonly string _dataDir;
    private readonly DispatcherQueue? _dispatcher;
    private readonly object _gate = new();
    private readonly Dictionary<int, LauncherRunState> _runsByNativeId = new();
    private readonly Dictionary<string, ProjectCardViewModel> _cardsById = new(StringComparer.Ordinal);
    private bool _initialized;
    private bool _disposed;

    public LauncherViewModel(ProjectStore store, string dataDir, DispatcherQueue? dispatcher, RevealerViewModel revealer)
    {
        _store = store;
        _revealer = revealer;
        _dataDir = dataDir;
        _dispatcher = dispatcher;
        LauncherInterop.LineReceived += OnNativeLine;
        LauncherInterop.Exited += OnNativeExit;
        _store.Changed += OnStoreChanged;
    }

    public Func<LaunchConfirmRequest, Task<LaunchConfirmResult?>>? ConfirmLaunchAsync { get; set; }

    public event Action<LauncherRunState>? FirstDataArrived;

    public event Action<LauncherRunState>? RevealerMatchFailed;

    public event Action<LauncherRunState, string>? LaunchScriptMissing;

    public ObservableCollection<ProjectCardViewModel> Cards { get; } = new();

    public bool IsEmpty => Cards.Count == 0;

    public string DataDir => _dataDir;

    [ObservableProperty]
    public partial bool GlobalSilent { get; set; }

    [ObservableProperty]
    public partial bool GlobalAutoRevealer { get; set; }

    partial void OnGlobalSilentChanged(bool value) => RefreshAllBadges();

    partial void OnGlobalAutoRevealerChanged(bool value) => RefreshAllBadges();

    public async Task InitializeAsync(CancellationToken ct = default)
    {
        if (_initialized)
        {
            await ReloadGlobalSettingsAsync(ct);
            RunOnUi(SyncCards);
            return;
        }
        _initialized = true;
        await _store.LoadAsync(_dataDir, ct);
        await ReloadGlobalSettingsAsync(ct);
        RunOnUi(SyncCards);
    }

    public async Task ReloadGlobalSettingsAsync(CancellationToken ct = default)
    {
        try
        {
            var settings = await AppSettings.LoadAsync(_dataDir, ct);
            GlobalSilent = settings.SilentLaunch;
            GlobalAutoRevealer = settings.AutoRevealer;
            RefreshAllBadges();
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _store.Changed -= OnStoreChanged;
        LauncherInterop.LineReceived -= OnNativeLine;
        LauncherInterop.Exited -= OnNativeExit;
        foreach (var card in _cardsById.Values.ToList())
        {
            DisposeRun(card.MainRun);
            DisposeRun(card.SatRun);
        }
    }


    public void SetViewportHeight(double viewportHeight)
    {
        if (viewportHeight <= 0) return;
        var logHeight = Math.Clamp(viewportHeight * 0.4, 200.0, 420.0);
        RunOnUi(() =>
        {
            foreach (var card in _cardsById.Values)
            {
                card.MainRun.LogHeight = logHeight;
                card.SatRun.LogHeight = logHeight;
            }
        });
    }

    public void RefreshThemeBrushes(bool isDark)
    {
        RunOnUi(() =>
        {
            foreach (var card in _cardsById.Values)
            {
                card.MainRun.RefreshThemeBrushes(isDark);
                card.SatRun.RefreshThemeBrushes(isDark);
            }
        });
    }


    internal async Task HandleLaunchAsync(LauncherRunState run)
    {
        if (_disposed) return;
        try
        {
            var project = run.Project;
            var (batPath, generatedLog) = await ResolveLaunchBatAsync(project, run.Slot);
            if (batPath is null)
            {
                var expected = run.Slot == "sat" ? "launch_satellite.bat" : "launch.bat";
                LaunchScriptMissing?.Invoke(run, expected);
                return;
            }

            await ReloadGlobalSettingsAsync();
            var effectiveSilent = project.EffectiveSilentLaunch(GlobalSilent);
            var effectiveAuto = project.EffectiveAutoRevealer(GlobalAutoRevealer);
            var auto = effectiveAuto;

            if (!effectiveSilent)
            {
                if (ConfirmLaunchAsync is null) return;
                var result = await ConfirmLaunchAsync(
                    new LaunchConfirmRequest(project, batPath, effectiveAuto, effectiveSilent));
                if (result is null) return;
                auto = result.Auto;
                var changed = false;
                if (result.Silent)
                {
                    project.SilentLaunchOverride = true;
                    changed = true;
                }
                if (auto != effectiveAuto)
                {
                    project.AutoRevealerOverride = auto;
                    changed = true;
                }
                if (changed)
                {
                    await _store.SaveAsync(_dataDir);
                    RefreshAllBadges();
                }
            }

            if (!StartInstance(run, batPath, generatedLog)) return;
            if (!auto) return;

            MinorMatch? match;
            try
            {
                match = await MinorMatcher.MatchForProjectAsync(project);
            }
            catch
            {
                match = null;
            }
            if (match is null)
            {
                run.AddLog("[revealer] match failed, skip");
                RevealerMatchFailed?.Invoke(run);
                return;
            }

            StartRevealerCompanion(run, match);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            run.AddLog($"[launch error] {ex.Message}");
        }
    }

    internal Task StopAsync(LauncherRunState run)
    {
        var gt = GameTypes.FindById(run.Project.Type);
        if (gt is not null)
        {
            try
            {
                Process.GetProcessesByName(StripExeExtension(gt.GameProcess))
                    .ToList()
                    .ForEach(KillQuietly);
            }
            catch
            {
            }
            KillProcesses(gt.ServerProcessNames);
        }
        CancelRevealerPending(run);
        try
        {
            _revealer.Stop();
        }
        catch
        {
        }
        StopPolling(run);
        StopNativeInstance(run);
        RunOnUi(() => run.GameAlive = false);
        run.AddLog("[stopped]");
        return Task.CompletedTask;
    }

    /// <summary>
    /// </summary>
    internal static async Task<(string? BatPath, string? GeneratedLog)> ResolveLaunchBatAsync(Project project, string slot)
    {
        if (slot == "sat")
        {
            var sat = Path.Combine(project.Path, "launch_satellite.bat");
            return File.Exists(sat) ? (sat, null) : (null, null);
        }

        foreach (var name in new[] { "launch.bat", "launch_terminal.bat" })
        {
            var candidate = Path.Combine(project.Path, name);
            if (File.Exists(candidate)) return (candidate, null);
        }

        var target = Path.Combine(project.Path, "launch.bat");
        string? generatedLog = null;
        if (!File.Exists(target))
        {
            await File.WriteAllTextAsync(target, GetBatContent(project.Type, project.Path));
            generatedLog = $"[generated launch.bat from registry: {target}]";
        }
        return (target, generatedLog);
    }

    internal static string GetBatContent(string variety, string projectPath)
    {
        var buf = new StringBuilder();
        buf.Append("@echo off\r\n");
        buf.Append($"cd /d \"{projectPath}\"\r\n");

        var gt = GameTypes.FindById(variety);
        if (gt is null)
        {
            buf.Append($"echo Unknown variety: {variety}\r\n");
            buf.Append("pause\r\n");
            return buf.ToString();
        }

        foreach (var cmd in gt.LaunchCmds)
        {
            var prefix = cmd.Background ? "start /min " : "";
            buf.Append(prefix);
            buf.Append(string.Join(" ", new[] { cmd.Exe }.Concat(cmd.Args)));
            buf.Append("\r\n");
        }
        foreach (var proc in gt.ServerProcessNames)
        {
            buf.Append($"taskkill /f /im {proc} >nul 2>&1\r\n");
        }
        buf.Append("exit\r\n");
        return buf.ToString();
    }

    private bool StartInstance(LauncherRunState run, string batPath, string? extraLog)
    {
        if (run.NativeId > 0 && !run.CmdExited && run.LaunchError is null) return false;

        StopPolling(run);
        CancelRevealerPending(run);
        StopNativeInstance(run);
        RunOnUi(() =>
        {
            run.Logs.Clear();
            run.HasLogs = false;
            run.Launched = false;
            run.CmdExited = false;
            run.GameSeen = false;
            run.GameAlive = false;
            run.LaunchError = null;
            run.RevealerPending = false;
        });

        run.BatName = Path.GetFileName(batPath);
        if (extraLog is not null) run.AddLog(extraLog);
        run.AddLog($"> {batPath}");

        var nativeId = LauncherInterop.Start(batPath, run.Project.Path);
        if (nativeId == 0)
        {
            RunOnUi(() =>
            {
                run.LaunchError = "native launcher start failed";
                run.Launched = true;
            });
            return false;
        }

        run.NativeId = nativeId;
        lock (_gate)
        {
            _runsByNativeId[nativeId] = run;
        }
        RunOnUi(() => run.Launched = true);
        StartPolling(run);
        return true;
    }

    private void StartRevealerCompanion(LauncherRunState run, MinorMatch match)
    {
        CancelRevealerPending(run);
        run.RevealerMinor = match.Minor;
        RunOnUi(() => run.RevealerPending = true);

        Action handler = null!;
        handler = () =>
        {
            _revealer.DataUpdated -= handler;
            if (ReferenceEquals(run.RevealerFirstDataHandler, handler))
                run.RevealerFirstDataHandler = null;
            RunOnUi(() => run.RevealerPending = false);
            run.AddLog($"[revealer] data detected ({match.Minor})");
            RunOnUi(() => FirstDataArrived?.Invoke(run));
        };
        run.RevealerFirstDataHandler = handler;
        _revealer.DataUpdated += handler;

        _revealer.Start(match.Variety, match.Minor);
        run.AddLog($"[revealer] waiting for shared memory ({match.Minor})");
    }

    private void CancelRevealerPending(LauncherRunState run)
    {
        if (run.RevealerFirstDataHandler is { } handler)
        {
            _revealer.DataUpdated -= handler;
            run.RevealerFirstDataHandler = null;
        }
        run.RevealerPending = false;
    }


    private void StartPolling(LauncherRunState run)
    {
        StopPolling(run);
        run.PollTimer = new System.Threading.Timer(
            async _ =>
            {
                try
                {
                    await PollTickAsync(run);
                }
                catch
                {
                }
            },
            null,
            TimeSpan.FromMilliseconds(1500),
            TimeSpan.FromMilliseconds(1500));
    }

    private static void StopPolling(LauncherRunState run)
    {
        run.PollTimer?.Dispose();
        run.PollTimer = null;
    }

    private async Task PollTickAsync(LauncherRunState run)
    {
        if (_disposed) return;
        if (Interlocked.Exchange(ref run.PollBusy, 1) == 1) return;
        try
        {
            var gt = GameTypes.FindById(run.Project.Type);
            if (gt is null)
            {
                StopPolling(run);
                return;
            }

            var alive = await Task.Run(() => IsProcessRunning(gt.GameProcess));
            if (_disposed) return;

            if (alive)
            {
                RunOnUi(() =>
                {
                    if (!run.GameSeen)
                    {
                        run.GameSeen = true;
                        run.AddLog($"[detected game process: {EnsureExeName(gt.GameProcess)}]");
                    }
                    run.GameAlive = true;
                });
            }
            else if (run.GameSeen)
            {
                RunOnUi(() => run.GameAlive = false);
                CancelRevealerPending(run);
                try
                {
                    _revealer.Stop();
                }
                catch
                {
                }
                await Task.Run(() => KillProcesses(gt.ServerProcessNames));
                StopPolling(run);
                run.AddLog("[game exited, daemons cleaned]");
            }
            else if (run.CmdExited)
            {
                StopPolling(run);
                run.AddLog($"[cmd exited without detecting game process: {EnsureExeName(gt.GameProcess)}]");
            }
        }
        finally
        {
            Interlocked.Exchange(ref run.PollBusy, 0);
        }
    }


    private void OnNativeLine(int id, string line)
    {
        if (FindRun(id) is { } run) run.AddLog(line);
    }

    private void OnNativeExit(int id, int code)
    {
        if (FindRun(id) is not { } run) return;
        RunOnUi(() => run.CmdExited = true);
        run.AddLog($"[cmd exited: {code}]");
    }

    private LauncherRunState? FindRun(int nativeId)
    {
        lock (_gate)
        {
            return _runsByNativeId.TryGetValue(nativeId, out var run) ? run : null;
        }
    }

    private void StopNativeInstance(LauncherRunState run)
    {
        if (run.NativeId <= 0) return;
        var id = run.NativeId;
        run.NativeId = 0;
        lock (_gate)
        {
            _runsByNativeId.Remove(id);
        }
        LauncherInterop.Stop(id);
    }

    private void DisposeRun(LauncherRunState run)
    {
        StopPolling(run);
        CancelRevealerPending(run);
        StopNativeInstance(run);
    }


    private void OnStoreChanged(object? sender, EventArgs e)
    {
        RunOnUi(() =>
        {
            _ = ReloadGlobalSettingsAsync();
            SyncCards();
        });
    }

    private void SyncCards()
    {
        var projects = _store.Projects;
        var ids = new HashSet<string>(projects.Select(p => p.Id), StringComparer.Ordinal);

        foreach (var id in _cardsById.Keys.Where(k => !ids.Contains(k)).ToList())
        {
            var removed = _cardsById[id];
            _cardsById.Remove(id);
            DisposeRun(removed.MainRun);
            DisposeRun(removed.SatRun);
        }

        var ordered = new List<ProjectCardViewModel>();
        foreach (var project in projects)
        {
            if (!_cardsById.TryGetValue(project.Id, out var card))
            {
                card = new ProjectCardViewModel(this, project);
                _cardsById[project.Id] = card;
            }
            else
            {
                card.Project = project;
            }
            card.RefreshSatellite();
            card.RefreshBadges(GlobalSilent, GlobalAutoRevealer);
            ordered.Add(card);
        }

        if (!Cards.SequenceEqual(ordered))
        {
            Cards.Clear();
            foreach (var card in ordered) Cards.Add(card);
        }
        OnPropertyChanged(nameof(IsEmpty));
    }

    private void RefreshAllBadges()
    {
        foreach (var card in _cardsById.Values)
        {
            card.RefreshBadges(GlobalSilent, GlobalAutoRevealer);
        }
    }


    internal bool RunOnUi(Action action)
    {
        var dispatcher = _dispatcher ?? ResolveDispatcher();
        if (dispatcher is null)
        {
            action();
            return true;
        }
        if (dispatcher.HasThreadAccess)
        {
            action();
            return true;
        }
        return dispatcher.TryEnqueue(() => action());
    }

    private DispatcherQueue? ResolveDispatcher()
    {
        try
        {
            return SEGAio.App.DispatcherQueue;
        }
        catch
        {
            return null;
        }
    }


    internal static string StripExeExtension(string processName)
    {
        var name = processName.Trim();
        return name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
    }

    internal static string EnsureExeName(string processName)
    {
        var name = processName.Trim();
        return name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name : $"{name}.exe";
    }

    internal static bool IsProcessRunning(string processName)
    {
        var name = StripExeExtension(processName);
        if (name.Length == 0) return false;
        Process[] processes;
        try
        {
            processes = Process.GetProcessesByName(name);
        }
        catch
        {
            return false;
        }
        try
        {
            return processes.Length > 0;
        }
        finally
        {
            foreach (var process in processes)
            {
                process.Dispose();
            }
        }
    }

    internal static void KillProcesses(IEnumerable<string> processNames)
    {
        foreach (var processName in processNames)
        {
            var name = StripExeExtension(processName ?? "");
            if (name.Length == 0) continue;
            try
            {
                foreach (var process in Process.GetProcessesByName(name))
                {
                    KillQuietly(process);
                }
            }
            catch
            {
            }
        }
    }

    private static void KillQuietly(Process process)
    {
        try
        {
            process.Kill();
        }
        catch
        {
        }
        process.Dispose();
    }
}

/// <summary>
/// </summary>
public sealed partial class ProjectCardViewModel : ObservableObject
{
    private bool _runsReady;

    public ProjectCardViewModel(LauncherViewModel owner, Project project)
    {
        MainRun = new LauncherRunState(owner, project, project.Id, "MAIN", "main");
        SatRun = new LauncherRunState(owner, project, $"{project.Id}#sat", "SAT", "sat");
        _runsReady = true;
        Project = project;
    }

    [ObservableProperty]
    public partial Project Project { get; set; } = null!;

    partial void OnProjectChanged(Project value)
    {
        OnPropertyChanged(nameof(TitleText));
        OnPropertyChanged(nameof(PathText));
        if (_runsReady)
        {
            MainRun.SetProject(value);
            SatRun.SetProject(value);
        }
    }

    public LauncherRunState MainRun { get; }

    public LauncherRunState SatRun { get; }

    public string TitleText => $"{Project.Name} ({Project.Type})";

    public string PathText => Project.Path;

    [ObservableProperty]
    public partial string? BadgeText { get; set; }

    public Visibility BadgeVisibility => BadgeText is null ? Visibility.Collapsed : Visibility.Visible;

    partial void OnBadgeTextChanged(string? value) => OnPropertyChanged(nameof(BadgeVisibility));

    [ObservableProperty]
    public partial Visibility SatVisibility { get; set; } = Visibility.Collapsed;

    public void RefreshBadges(bool globalSilent, bool globalAutoRevealer)
    {
        var project = Project;
        var parts = new List<string>();

        var effectiveSilent = project.EffectiveSilentLaunch(globalSilent);
        if (effectiveSilent != globalSilent)
        {
            parts.Add(project.SilentLaunchOverride == true ? "静默: 本项目开" : "静默: 本项目关");
        }
        else if (effectiveSilent)
        {
            parts.Add("静默: 全局开");
        }

        var effectiveAuto = project.EffectiveAutoRevealer(globalAutoRevealer);
        if (effectiveAuto != globalAutoRevealer)
        {
            parts.Add(project.AutoRevealerOverride == true ? "伴随 Revealer: 本项目开" : "伴随 Revealer: 本项目关");
        }
        else if (effectiveAuto)
        {
            parts.Add("伴随 Revealer: 全局开");
        }

        BadgeText = parts.Count == 0 ? null : string.Join("  ·  ", parts);
    }

    public void RefreshSatellite()
    {
        var hasSatellite = File.Exists(Path.Combine(Project.Path, "launch_satellite.bat"));
        SatVisibility = hasSatellite ? Visibility.Visible : Visibility.Collapsed;
    }
}

/// <summary>
/// </summary>
public sealed partial class LauncherRunState : ObservableObject
{
    private const int MaxLogLines = 500;

    private readonly LauncherViewModel _owner;

    public LauncherRunState(LauncherViewModel owner, Project project, string key, string label, string slot)
    {
        _owner = owner;
        Project = project;
        Key = key;
        Label = label;
        Slot = slot;
        LaunchCommand = new AsyncRelayCommand(() => _owner.HandleLaunchAsync(this));
        StopCommand = new AsyncRelayCommand(() => _owner.StopAsync(this));
        ToggleLogCommand = new RelayCommand(() => LogExpanded = !LogExpanded);
        RefreshThemeBrushes(ResolveIsDark());
    }

    public Project Project { get; private set; }

    internal void SetProject(Project project)
    {
        Project = project;
        OnPropertyChanged(nameof(Project));
    }

    public string Key { get; }

    public string Label { get; }

    public string Slot { get; }

    public IAsyncRelayCommand LaunchCommand { get; }

    public IAsyncRelayCommand StopCommand { get; }

    public IRelayCommand ToggleLogCommand { get; }

    internal int NativeId { get; set; }

    internal System.Threading.Timer? PollTimer { get; set; }

    internal int PollBusy;

    internal Action? RevealerFirstDataHandler { get; set; }

    internal string? RevealerMinor { get; set; }

    public ObservableCollection<string> Logs { get; } = new();

    [ObservableProperty]
    public partial string BatName { get; set; } = "";

    [ObservableProperty]
    public partial bool LogExpanded { get; set; }

    [ObservableProperty]
    public partial bool Launched { get; set; }

    [ObservableProperty]
    public partial bool CmdExited { get; set; }

    [ObservableProperty]
    public partial bool GameSeen { get; set; }

    [ObservableProperty]
    public partial bool GameAlive { get; set; }

    [ObservableProperty]
    public partial string? LaunchError { get; set; }

    [ObservableProperty]
    public partial bool RevealerPending { get; set; }

    [ObservableProperty]
    public partial bool HasLogs { get; set; }

    [ObservableProperty]
    public partial double LogHeight { get; set; } = 280;

    [ObservableProperty]
    public partial Brush StatusForeground { get; set; } = new SolidColorBrush(Colors.Gray);

    [ObservableProperty]
    public partial Brush StatusBackground { get; set; } = new SolidColorBrush(Colors.Gray);

    [ObservableProperty]
    public partial Brush StatusBorderBrush { get; set; } = new SolidColorBrush(Colors.Gray);

    [ObservableProperty]
    public partial Brush LogBackground { get; set; } = new SolidColorBrush(Colors.Gray);

    [ObservableProperty]
    public partial Brush LogForeground { get; set; } = new SolidColorBrush(Colors.Gray);

    [ObservableProperty]
    public partial Brush LogSubtleForeground { get; set; } = new SolidColorBrush(Colors.Gray);

    public string StatusText
    {
        get
        {
            if (!Launched) return "Idle";
            if (LaunchError is not null) return "Launch failed";
            if (GameAlive) return "Running";
            if (GameSeen) return "Ending…";
            if (CmdExited) return "Idle";
            return "Starting…";
        }
    }

    public string BatDisplayText => BatName.Length > 0 ? BatName : $"{Slot} launch script";

    public bool CanLaunch => !GameAlive;

    public bool CanStop => GameAlive;

    public Visibility LogVisibility => LogExpanded ? Visibility.Visible : Visibility.Collapsed;

    public string LogChevronGlyph => LogExpanded ? "\uE70E" : "\uE70D";

    public Visibility EmptyLogVisibility => HasLogs ? Visibility.Collapsed : Visibility.Visible;

    public Visibility LogsVisibility => HasLogs ? Visibility.Visible : Visibility.Collapsed;

    partial void OnHasLogsChanged(bool value)
    {
        OnPropertyChanged(nameof(EmptyLogVisibility));
        OnPropertyChanged(nameof(LogsVisibility));
    }

    partial void OnBatNameChanged(string value) => OnPropertyChanged(nameof(BatDisplayText));

    partial void OnLogExpandedChanged(bool value)
    {
        OnPropertyChanged(nameof(LogVisibility));
        OnPropertyChanged(nameof(LogChevronGlyph));
    }

    partial void OnLaunchedChanged(bool value) => OnPropertyChanged(nameof(StatusText));

    partial void OnCmdExitedChanged(bool value) => OnPropertyChanged(nameof(StatusText));

    partial void OnGameSeenChanged(bool value) => OnPropertyChanged(nameof(StatusText));

    partial void OnLaunchErrorChanged(string? value) => OnPropertyChanged(nameof(StatusText));

    partial void OnGameAliveChanged(bool value)
    {
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(CanLaunch));
        OnPropertyChanged(nameof(CanStop));
        RefreshStatusBrushes();
    }

    public void AddLog(string line)
    {
        _owner.RunOnUi(() =>
        {
            HasLogs = true;
            Logs.Add(line);
            while (Logs.Count > MaxLogLines)
            {
                Logs.RemoveAt(0);
            }
        });
    }

    internal void RefreshThemeBrushes(bool isDark)
    {
        if (isDark)
        {
            LogBackground = Solid(0x0D, 0x11, 0x17);
            LogForeground = Solid(0xE6, 0xED, 0xF3);
            LogSubtleForeground = Solid(0x8B, 0x94, 0x9E);
        }
        else
        {
            LogBackground = Solid(0xF6, 0xF8, 0xFA);
            LogForeground = Solid(0x1F, 0x23, 0x28);
            LogSubtleForeground = Solid(0x59, 0x63, 0x6E);
        }
        RefreshStatusBrushes();
    }

    private void RefreshStatusBrushes()
    {
        if (GameAlive)
        {
            var green = Solid(0x16, 0x8A, 0x3C);
            StatusForeground = green;
            StatusBackground = new SolidColorBrush(green.Color) { Opacity = 0.12 };
            StatusBorderBrush = new SolidColorBrush(green.Color) { Opacity = 0.4 };
            return;
        }

        var secondary = ThemeBrushes.Get("TextFillColorSecondaryBrush");
        StatusForeground = secondary;
        if (secondary is SolidColorBrush solid)
        {
            StatusBackground = new SolidColorBrush(solid.Color) { Opacity = 0.12 };
            StatusBorderBrush = new SolidColorBrush(solid.Color) { Opacity = 0.4 };
        }
        else
        {
            StatusBackground = secondary;
            StatusBorderBrush = secondary;
        }
    }

    private static SolidColorBrush Solid(byte r, byte g, byte b) =>
        new(ColorHelper.FromArgb(255, r, g, b));

    private static bool ResolveIsDark()
    {
        try
        {
            return Application.Current.RequestedTheme == ApplicationTheme.Dark;
        }
        catch
        {
            return false;
        }
    }
}
