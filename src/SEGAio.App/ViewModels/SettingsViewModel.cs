using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using SEGAio.Core.Services;
using SEGAio.Models;

namespace SEGAio.ViewModels;

/// <summary>
/// </summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly string _dataDir;
    private readonly DispatcherQueue _dispatcher;
    private AppSettings? _settings;
    private CancellationTokenSource? _operationCts;

    public SettingsViewModel(string dataDir, DispatcherQueue dispatcher)
    {
        _dataDir = dataDir;
        _dispatcher = dispatcher;
    }

    public string DataDir => _dataDir;

    public Action<ElementTheme>? ApplyTheme { get; set; }

    public Action<SystemBackdrop>? ApplyMaterial { get; set; }

    public event Action<InfoBarSeverity, string, string>? InfoRequested;

    [ObservableProperty]
    public partial int ThemeIndex { get; set; }

    [ObservableProperty]
    public partial int LanguageIndex { get; set; }

    [ObservableProperty]
    public partial int MaterialIndex { get; set; }

    [ObservableProperty]
    public partial bool SilentLaunch { get; set; }

    [ObservableProperty]
    public partial bool AutoRevealer { get; set; }

    [ObservableProperty]
    public partial string SegatoolsVersionText { get; set; } = "无数据";

    [ObservableProperty]
    public partial string ChuniioVersionText { get; set; } = "版本未知，点击检查更新";

    [ObservableProperty]
    public partial int UpdateProgress { get; set; }

    [ObservableProperty]
    public partial bool IsUpdating { get; set; }

    [ObservableProperty]
    public partial bool IsCheckingChuniio { get; set; }

    /// <summary>
    /// </summary>
    public async Task InitializeAsync()
    {
        var settings = await AppSettings.LoadAsync(_dataDir);
        _settings = settings;
        ThemeIndex = settings.ThemeMode switch
        {
            AppThemeMode.Light => 1,
            AppThemeMode.Dark => 2,
            _ => 0,
        };
        LanguageIndex = LanguageToIndex(settings.Language);
        MaterialIndex = settings.WindowMaterial switch
        {
            WindowMaterial.Acrylic => 1,
            WindowMaterial.Tabbed => 2,
            _ => 0,
        };
        SilentLaunch = settings.SilentLaunch;
        AutoRevealer = settings.AutoRevealer;

        ApplyThemeFromIndex(ThemeIndex);
        ApplyMaterialFromIndex(MaterialIndex);

        await RefreshSegatoolsVersionAsync();
        await RefreshChuniioVersionTextAsync();
    }

    public void CancelOperations() => _operationCts?.Cancel();

    private async Task<AppSettings> EnsureSettingsAsync()
    {
        _settings ??= await AppSettings.LoadAsync(_dataDir);
        return _settings;
    }

    private void ShowInfo(InfoBarSeverity severity, string title, string message) =>
        InfoRequested?.Invoke(severity, title, message);


    public async Task SetThemeAsync(int selectedIndex)
    {
        ThemeIndex = selectedIndex;
        try
        {
            ApplyThemeFromIndex(selectedIndex);
            var settings = await EnsureSettingsAsync();
            settings.ThemeMode = selectedIndex switch
            {
                1 => AppThemeMode.Light,
                2 => AppThemeMode.Dark,
                _ => AppThemeMode.System,
            };
            await settings.SaveAsync(_dataDir);
        }
        catch (Exception ex)
        {
            ShowInfo(InfoBarSeverity.Error, "保存主题失败", ex.Message);
        }
    }

    private void ApplyThemeFromIndex(int selectedIndex)
    {
        var theme = selectedIndex switch
        {
            1 => ElementTheme.Light,
            2 => ElementTheme.Dark,
            _ => ElementTheme.Default,
        };
        ApplyTheme?.Invoke(theme);
    }

    public async Task SetLanguageAsync(int selectedIndex)
    {
        LanguageIndex = selectedIndex;
        try
        {
            var settings = await EnsureSettingsAsync();
            settings.Language = selectedIndex switch
            {
                1 => "zh_TW",
                2 => "en",
                _ => "zh",
            };
            await settings.SaveAsync(_dataDir);
        }
        catch (Exception ex)
        {
            ShowInfo(InfoBarSeverity.Error, "保存语言失败", ex.Message);
        }
    }

    private static int LanguageToIndex(string? language)
    {
        if (string.IsNullOrEmpty(language)) return 0;
        if (language.StartsWith("en", StringComparison.OrdinalIgnoreCase)) return 2;
        if (language.Contains("TW", StringComparison.OrdinalIgnoreCase)) return 1;
        return 0;
    }

    public async Task SetMaterialAsync(int selectedIndex)
    {
        MaterialIndex = selectedIndex;
        try
        {
            ApplyMaterialFromIndex(selectedIndex);
            var settings = await EnsureSettingsAsync();
            settings.WindowMaterial = selectedIndex switch
            {
                1 => WindowMaterial.Acrylic,
                2 => WindowMaterial.Tabbed,
                _ => WindowMaterial.Mica,
            };
            await settings.SaveAsync(_dataDir);
        }
        catch (Exception ex)
        {
            ShowInfo(InfoBarSeverity.Error, "保存窗口材质失败", ex.Message);
        }
    }

    private void ApplyMaterialFromIndex(int selectedIndex)
    {
        SystemBackdrop backdrop = selectedIndex switch
        {
            1 => new DesktopAcrylicBackdrop(),
            2 => new MicaBackdrop { Kind = Microsoft.UI.Composition.SystemBackdrops.MicaKind.BaseAlt },
            _ => new MicaBackdrop(),
        };
        ApplyMaterial?.Invoke(backdrop);
    }


    public async Task SetSilentLaunchAsync(bool isOn)
    {
        SilentLaunch = isOn;
        try
        {
            var settings = await EnsureSettingsAsync();
            settings.SilentLaunch = isOn;
            await settings.SaveAsync(_dataDir);
        }
        catch (Exception ex)
        {
            ShowInfo(InfoBarSeverity.Error, "保存启动行为失败", ex.Message);
        }
    }

    public async Task SetAutoRevealerAsync(bool isOn)
    {
        AutoRevealer = isOn;
        try
        {
            var settings = await EnsureSettingsAsync();
            settings.AutoRevealer = isOn;
            await settings.SaveAsync(_dataDir);
        }
        catch (Exception ex)
        {
            ShowInfo(InfoBarSeverity.Error, "保存启动行为失败", ex.Message);
        }
    }

    // ── segatools ──

    private async Task RefreshSegatoolsVersionAsync(string? version = null)
    {
        try
        {
            var current = version ?? await SegatoolsUpdater.SavedVersionAsync(_dataDir);
            SegatoolsVersionText = string.IsNullOrEmpty(current) ? "无数据" : current;
        }
        catch (Exception ex)
        {
            ShowInfo(InfoBarSeverity.Error, "读取 segatools 版本失败", ex.Message);
        }
    }

    private CancellationToken NewOperationToken()
    {
        _operationCts?.Cancel();
        _operationCts?.Dispose();
        _operationCts = new CancellationTokenSource();
        return _operationCts.Token;
    }

    private sealed class DispatcherProgress(DispatcherQueue dispatcher, Action<int> handler) : IProgress<int>
    {
        public void Report(int value) => dispatcher.TryEnqueue(() => handler(value));
    }

    public async Task OnlineUpdateAsync()
    {
        if (IsUpdating) return;
        var ct = NewOperationToken();
        IsUpdating = true;
        try
        {
            var progress = new DispatcherProgress(_dispatcher,
                pct => UpdateProgress = Math.Clamp(pct, 0, 100));
            var version = await SegatoolsUpdater.OnlineUpdateAsync(_dataDir, progress, ct);
            await RefreshSegatoolsVersionAsync(version);
            ShowInfo(
                InfoBarSeverity.Success,
                "已更新",
                string.IsNullOrEmpty(version) ? "segatools 已更新" : $"segatools v{version}");
        }
        catch (OperationCanceledException)
        {
            ShowInfo(InfoBarSeverity.Warning, "已取消", "在线更新已取消");
        }
        catch (Exception ex)
        {
            ShowInfo(InfoBarSeverity.Error, "更新失败", ex.Message);
        }
        finally
        {
            IsUpdating = false;
            UpdateProgress = 0;
        }
    }

    public async Task LocalUpdateAsync(string zipPath)
    {
        if (IsUpdating) return;
        var ct = NewOperationToken();
        IsUpdating = true;
        try
        {
            var version = await SegatoolsUpdater.LocalUpdateAsync(_dataDir, zipPath, ct);
            await RefreshSegatoolsVersionAsync(version);
            ShowInfo(
                InfoBarSeverity.Success,
                "已更新",
                string.IsNullOrEmpty(version) ? "segatools 已更新" : $"segatools v{version}");
        }
        catch (OperationCanceledException)
        {
            ShowInfo(InfoBarSeverity.Warning, "已取消", "本地更新已取消");
        }
        catch (Exception ex)
        {
            ShowInfo(InfoBarSeverity.Error, "更新失败", ex.Message);
        }
        finally
        {
            IsUpdating = false;
            UpdateProgress = 0;
        }
    }

    public async Task<bool> ResetSegatoolsAsync()
    {
        if (IsUpdating) return false;
        IsUpdating = true;
        try
        {
            await SegatoolsUpdater.ResetAsync(_dataDir);
            await RefreshSegatoolsVersionAsync();
            ShowInfo(InfoBarSeverity.Success, "已重置", "segatools 版本记录已清除");
            return true;
        }
        catch (Exception ex)
        {
            ShowInfo(InfoBarSeverity.Error, "重置失败", ex.Message);
            return false;
        }
        finally
        {
            IsUpdating = false;
            UpdateProgress = 0;
        }
    }


    private async Task RefreshChuniioVersionTextAsync()
    {
        try
        {
            var current = await ChuniioRsUpdater.SavedVersionAsync(_dataDir);
            ChuniioVersionText = current is null ? "未下载（点击检查更新）" : $"当前版本 {current}";
        }
        catch (Exception ex)
        {
            ChuniioVersionText = "版本读取失败";
            ShowInfo(InfoBarSeverity.Error, "读取 chuniio-rs 版本失败", ex.Message);
        }
    }

    public async Task CheckChuniioUpdateAsync()
    {
        if (IsCheckingChuniio) return;
        IsCheckingChuniio = true;
        ChuniioVersionText = "检查中…";
        try
        {
            var (current, latest, hasUpdate) =
                await ChuniioRsUpdater.CheckUpdateAsync(_dataDir, NewOperationToken());
            if (current is null)
            {
                ChuniioVersionText = latest is null ? "未下载" : $"未下载（最新 {latest}）";
            }
            else if (hasUpdate)
            {
                ChuniioVersionText = $"当前 {current}，有新版本 {latest}";
                ShowInfo(InfoBarSeverity.Success, "chuniio-rs 有新版本", $"最新版本 {latest}，当前 {current}");
            }
            else
            {
                ChuniioVersionText = latest is null
                    ? $"当前版本 {current}（在线检查未完成）"
                    : $"当前版本 {current}（已是最新）";
            }
        }
        catch (OperationCanceledException)
        {
            ChuniioVersionText = "检查已取消";
        }
        catch (Exception ex)
        {
            ChuniioVersionText = "检查失败";
            ShowInfo(InfoBarSeverity.Error, "检查 chuniio-rs 更新失败", ex.Message);
        }
        finally
        {
            IsCheckingChuniio = false;
        }
    }
}
