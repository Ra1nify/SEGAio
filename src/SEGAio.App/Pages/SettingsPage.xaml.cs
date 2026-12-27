using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using SEGAio.Core.Services;
using SEGAio.Models;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace SEGAio.Pages;

/// <summary>
/// 设置页（在 Spike 版 Expander 布局上补全功能）：主题/窗口材质即时生效、语言重启生效、
/// 启动行为全局开关、segatools 在线/本地更新与重置、chuniio-rs 版本检查、打开数据文件夹。
/// 全部异步操作带 CancellationToken，失败经页顶 InfoBar 显示，不使用模态弹窗。
/// </summary>
public sealed partial class SettingsPage : Page
{
    private AppSettings? _settings;
    private CancellationTokenSource? _operationCts;
    private bool _suppress;
    private bool _updating;

    public SettingsPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    // 主代理在 App.xaml.cs 提供的统一数据目录（packaged→LocalFolder，未打包→exeDir/data）
    private static string DataDir => DataPaths.DataDir;

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            _suppress = true;
            var settings = await AppSettings.LoadAsync(DataDir);
            _settings = settings;
            ThemeCombo.SelectedIndex = settings.ThemeMode switch
            {
                AppThemeMode.Light => 1,
                AppThemeMode.Dark => 2,
                _ => 0,
            };
            LanguageCombo.SelectedIndex = LanguageToIndex(settings.Language);
            MaterialCombo.SelectedIndex = settings.WindowMaterial switch
            {
                WindowMaterial.Acrylic => 1,
                WindowMaterial.Tabbed => 2,
                _ => 0,
            };
            SilentLaunchToggle.IsOn = settings.SilentLaunch;
            AutoRevealerToggle.IsOn = settings.AutoRevealer;
            _suppress = false;

            // 与启动时主代理的应用逻辑一致：进本页即按已保存值刷新窗口外观（不重复落盘）
            ApplyTheme(ThemeCombo.SelectedIndex);
            ApplyMaterial(MaterialCombo.SelectedIndex);

            await RefreshSegatoolsVersionAsync();
            await RefreshChuniioVersionTextAsync();
        }
        catch (Exception ex)
        {
            _suppress = false;
            ShowInfo(InfoBarSeverity.Error, "加载设置失败", ex.Message);
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _operationCts?.Cancel();
    }

    private async Task<AppSettings> EnsureSettingsAsync()
    {
        _settings ??= await AppSettings.LoadAsync(DataDir);
        return _settings;
    }

    // ── 外观 ──

    private async void OnThemeSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppress || ThemeCombo.SelectedIndex < 0) return;
        try
        {
            ApplyTheme(ThemeCombo.SelectedIndex);
            var settings = await EnsureSettingsAsync();
            settings.ThemeMode = ThemeCombo.SelectedIndex switch
            {
                1 => AppThemeMode.Light,
                2 => AppThemeMode.Dark,
                _ => AppThemeMode.System,
            };
            await settings.SaveAsync(DataDir);
        }
        catch (Exception ex)
        {
            ShowInfo(InfoBarSeverity.Error, "保存主题失败", ex.Message);
        }
    }

    private static void ApplyTheme(int selectedIndex)
    {
        var theme = selectedIndex switch
        {
            1 => ElementTheme.Light,
            2 => ElementTheme.Dark,
            _ => ElementTheme.Default,
        };
        try
        {
            // Window 本身无 RequestedTheme：设在窗口根元素（Frame）上向子树传播即窗口级生效
            if (global::SEGAio.App.Window.Content is FrameworkElement root)
            {
                root.RequestedTheme = theme;
            }
        }
        catch
        {
            // 窗口未就绪时吞掉（启动阶段由主代理统一应用）
        }
    }

    private async void OnLanguageSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppress || LanguageCombo.SelectedIndex < 0) return;
        try
        {
            var settings = await EnsureSettingsAsync();
            settings.Language = LanguageCombo.SelectedIndex switch
            {
                1 => "zh_TW",
                2 => "en",
                _ => "zh",
            };
            await settings.SaveAsync(DataDir);
            // 注：语言切换重启应用后生效（与 Flutter 版由壳子持有 Locale 的语义一致）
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

    private async void OnMaterialSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppress || MaterialCombo.SelectedIndex < 0) return;
        try
        {
            ApplyMaterial(MaterialCombo.SelectedIndex);
            var settings = await EnsureSettingsAsync();
            settings.WindowMaterial = MaterialCombo.SelectedIndex switch
            {
                1 => WindowMaterial.Acrylic,
                2 => WindowMaterial.Tabbed,
                _ => WindowMaterial.Mica,
            };
            await settings.SaveAsync(DataDir);
        }
        catch (Exception ex)
        {
            ShowInfo(InfoBarSeverity.Error, "保存窗口材质失败", ex.Message);
        }
    }

    private static void ApplyMaterial(int selectedIndex)
    {
        SystemBackdrop backdrop = selectedIndex switch
        {
            1 => new DesktopAcrylicBackdrop(),
            2 => new MicaBackdrop { Kind = Microsoft.UI.Composition.SystemBackdrops.MicaKind.BaseAlt },
            _ => new MicaBackdrop(),
        };
        try
        {
            global::SEGAio.App.Window.SystemBackdrop = backdrop;
        }
        catch
        {
            // 不支持的系统/材质组合时静默失败（已保存的设置在下次启动仍会重试）
        }
    }

    // ── 启动行为 ──

    private async void OnSilentLaunchToggled(object sender, RoutedEventArgs e)
    {
        if (_suppress) return;
        try
        {
            var settings = await EnsureSettingsAsync();
            settings.SilentLaunch = SilentLaunchToggle.IsOn;
            await settings.SaveAsync(DataDir);
        }
        catch (Exception ex)
        {
            ShowInfo(InfoBarSeverity.Error, "保存启动行为失败", ex.Message);
        }
    }

    private async void OnAutoRevealerToggled(object sender, RoutedEventArgs e)
    {
        if (_suppress) return;
        try
        {
            var settings = await EnsureSettingsAsync();
            settings.AutoRevealer = AutoRevealerToggle.IsOn;
            await settings.SaveAsync(DataDir);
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
            var current = version ?? await SegatoolsUpdater.SavedVersionAsync(DataDir);
            SegatoolsVersionText.Text = string.IsNullOrEmpty(current) ? "无数据" : current;
        }
        catch (Exception ex)
        {
            ShowInfo(InfoBarSeverity.Error, "读取 segatools 版本失败", ex.Message);
        }
    }

    private void SetUpdating(bool updating)
    {
        _updating = updating;
        OnlineUpdateButton.IsEnabled = !updating;
        LocalUpdateButton.IsEnabled = !updating;
        ResetSegatoolsButton.IsEnabled = !updating;
        UpdateProgressPanel.Visibility = updating ? Visibility.Visible : Visibility.Collapsed;
        if (!updating)
        {
            UpdateProgress.Value = 0;
            UpdateProgressText.Text = "0%";
        }
    }

    private CancellationToken NewOperationToken()
    {
        _operationCts?.Cancel();
        _operationCts?.Dispose();
        _operationCts = new CancellationTokenSource();
        return _operationCts.Token;
    }

    private async void OnOnlineUpdateClick(object sender, RoutedEventArgs e)
    {
        if (_updating) return;
        var ct = NewOperationToken();
        SetUpdating(true);
        try
        {
            var progress = new Progress<int>(pct =>
            {
                var value = Math.Clamp(pct, 0, 100);
                UpdateProgress.Value = value;
                UpdateProgressText.Text = $"{value}%";
            });
            var version = await SegatoolsUpdater.OnlineUpdateAsync(DataDir, progress, ct);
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
            SetUpdating(false);
        }
    }

    private async void OnLocalUpdateClick(object sender, RoutedEventArgs e)
    {
        if (_updating) return;

        var picker = new FileOpenPicker
        {
            ViewMode = PickerViewMode.Thumbnail,
            SuggestedStartLocation = PickerLocationId.Downloads,
        };
        picker.FileTypeFilter.Add(".zip");
        InitializeWithWindow.Initialize(picker, global::SEGAio.App.WindowHandle);
        var file = await picker.PickSingleFileAsync();
        if (file is null) return;

        var ct = NewOperationToken();
        SetUpdating(true);
        try
        {
            var version = await SegatoolsUpdater.LocalUpdateAsync(DataDir, file.Path, ct);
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
            SetUpdating(false);
        }
    }

    private async void OnResetSegatoolsClick(object sender, RoutedEventArgs e)
    {
        if (_updating) return;
        SetUpdating(true);
        try
        {
            await SegatoolsUpdater.ResetAsync(DataDir);
            await RefreshSegatoolsVersionAsync();
            SegatoolsExpander.IsExpanded = false;
            ShowInfo(InfoBarSeverity.Success, "已重置", "segatools 版本记录已清除");
        }
        catch (Exception ex)
        {
            ShowInfo(InfoBarSeverity.Error, "重置失败", ex.Message);
        }
        finally
        {
            SetUpdating(false);
        }
    }

    // ── chuniio-rs（状态栏检查归主代理，本页仅显示版本并提供检查按钮） ──

    private async Task RefreshChuniioVersionTextAsync()
    {
        try
        {
            var current = await ChuniioRsUpdater.SavedVersionAsync(DataDir);
            ChuniioVersionText.Text = current is null ? "未下载（点击检查更新）" : $"当前版本 {current}";
        }
        catch (Exception ex)
        {
            ChuniioVersionText.Text = "版本读取失败";
            ShowInfo(InfoBarSeverity.Error, "读取 chuniio-rs 版本失败", ex.Message);
        }
    }

    private async void OnCheckChuniioClick(object sender, RoutedEventArgs e)
    {
        CheckChuniioButton.IsEnabled = false;
        ChuniioVersionText.Text = "检查中…";
        try
        {
            var (current, latest, hasUpdate) =
                await ChuniioRsUpdater.CheckUpdateAsync(DataDir, NewOperationToken());
            if (current is null)
            {
                ChuniioVersionText.Text = latest is null ? "未下载" : $"未下载（最新 {latest}）";
            }
            else if (hasUpdate)
            {
                ChuniioVersionText.Text = $"当前 {current}，有新版本 {latest}";
                ShowInfo(InfoBarSeverity.Success, "chuniio-rs 有新版本", $"最新版本 {latest}，当前 {current}");
            }
            else
            {
                ChuniioVersionText.Text = latest is null
                    ? $"当前版本 {current}（在线检查未完成）"
                    : $"当前版本 {current}（已是最新）";
            }
        }
        catch (OperationCanceledException)
        {
            ChuniioVersionText.Text = "检查已取消";
        }
        catch (Exception ex)
        {
            ChuniioVersionText.Text = "检查失败";
            ShowInfo(InfoBarSeverity.Error, "检查 chuniio-rs 更新失败", ex.Message);
        }
        finally
        {
            CheckChuniioButton.IsEnabled = true;
        }
    }

    // ── 数据存储 ──

    private void OnOpenFolderClick(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(DataDir);
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{DataDir}\"",
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            ShowInfo(InfoBarSeverity.Error, "打开文件夹失败", ex.Message);
        }
    }

    private void ShowInfo(InfoBarSeverity severity, string title, string message)
    {
        StatusInfoBar.Severity = severity;
        StatusInfoBar.Title = title;
        StatusInfoBar.Message = message;
        StatusInfoBar.IsOpen = true;
    }
}
