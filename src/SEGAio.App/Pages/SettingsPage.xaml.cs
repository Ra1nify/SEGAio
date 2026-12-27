using System.ComponentModel;
using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using SEGAio.ViewModels;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace SEGAio.Pages;

/// <summary>
/// </summary>
public sealed partial class SettingsPage : Page
{
    private bool _suppress;

    public SettingsViewModel ViewModel { get; }

    public SettingsPage(SettingsViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        ViewModel.ApplyTheme = theme =>
        {
            try
            {
                if (global::SEGAio.App.Window.Content is FrameworkElement root)
                {
                    root.RequestedTheme = theme;
                }
            }
            catch
            {
            }
        };
        ViewModel.ApplyMaterial = backdrop =>
        {
            try
            {
                global::SEGAio.App.Window.SystemBackdrop = backdrop;
            }
            catch
            {
            }
        };
        ViewModel.InfoRequested += (severity, title, message) => ShowInfo(severity, title, message);
        ViewModel.PropertyChanged += OnViewModelPropertyChanged;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            await ViewModel.InitializeAsync();
            SyncControlsFromViewModel();
        }
        catch (Exception ex)
        {
            ShowInfo(InfoBarSeverity.Error, "加载设置失败", ex.Message);
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        ViewModel.CancelOperations();
    }


    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(SettingsViewModel.ThemeIndex):
                SyncCombo(ThemeCombo, ViewModel.ThemeIndex);
                break;
            case nameof(SettingsViewModel.LanguageIndex):
                SyncCombo(LanguageCombo, ViewModel.LanguageIndex);
                break;
            case nameof(SettingsViewModel.MaterialIndex):
                SyncCombo(MaterialCombo, ViewModel.MaterialIndex);
                break;
            case nameof(SettingsViewModel.SilentLaunch):
                SyncToggle(SilentLaunchToggle, ViewModel.SilentLaunch);
                break;
            case nameof(SettingsViewModel.AutoRevealer):
                SyncToggle(AutoRevealerToggle, ViewModel.AutoRevealer);
                break;
            case nameof(SettingsViewModel.SegatoolsVersionText):
                SegatoolsVersionText.Text = ViewModel.SegatoolsVersionText;
                break;
            case nameof(SettingsViewModel.ChuniioVersionText):
                ChuniioVersionText.Text = ViewModel.ChuniioVersionText;
                break;
            case nameof(SettingsViewModel.UpdateProgress):
                UpdateProgress.Value = ViewModel.UpdateProgress;
                UpdateProgressText.Text = $"{ViewModel.UpdateProgress}%";
                break;
            case nameof(SettingsViewModel.IsUpdating):
                SyncUpdatingControls();
                break;
            case nameof(SettingsViewModel.IsCheckingChuniio):
                CheckChuniioButton.IsEnabled = !ViewModel.IsCheckingChuniio;
                break;
        }
    }

    private void SyncControlsFromViewModel()
    {
        SyncCombo(ThemeCombo, ViewModel.ThemeIndex);
        SyncCombo(LanguageCombo, ViewModel.LanguageIndex);
        SyncCombo(MaterialCombo, ViewModel.MaterialIndex);
        SyncToggle(SilentLaunchToggle, ViewModel.SilentLaunch);
        SyncToggle(AutoRevealerToggle, ViewModel.AutoRevealer);
        SegatoolsVersionText.Text = ViewModel.SegatoolsVersionText;
        ChuniioVersionText.Text = ViewModel.ChuniioVersionText;
        SyncUpdatingControls();
        UpdateProgress.Value = ViewModel.UpdateProgress;
        UpdateProgressText.Text = $"{ViewModel.UpdateProgress}%";
        CheckChuniioButton.IsEnabled = !ViewModel.IsCheckingChuniio;
    }

    private void SyncCombo(ComboBox combo, int selectedIndex)
    {
        _suppress = true;
        try
        {
            combo.SelectedIndex = selectedIndex;
        }
        finally
        {
            _suppress = false;
        }
    }

    private void SyncToggle(ToggleSwitch toggle, bool isOn)
    {
        _suppress = true;
        try
        {
            toggle.IsOn = isOn;
        }
        finally
        {
            _suppress = false;
        }
    }

    private void SyncUpdatingControls()
    {
        var updating = ViewModel.IsUpdating;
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


    private async void OnThemeSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppress || ThemeCombo.SelectedIndex < 0) return;
        await ViewModel.SetThemeAsync(ThemeCombo.SelectedIndex);
    }

    private async void OnLanguageSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppress || LanguageCombo.SelectedIndex < 0) return;
        await ViewModel.SetLanguageAsync(LanguageCombo.SelectedIndex);
    }

    private async void OnMaterialSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppress || MaterialCombo.SelectedIndex < 0) return;
        await ViewModel.SetMaterialAsync(MaterialCombo.SelectedIndex);
    }

    private async void OnSilentLaunchToggled(object sender, RoutedEventArgs e)
    {
        if (_suppress) return;
        await ViewModel.SetSilentLaunchAsync(SilentLaunchToggle.IsOn);
    }

    private async void OnAutoRevealerToggled(object sender, RoutedEventArgs e)
    {
        if (_suppress) return;
        await ViewModel.SetAutoRevealerAsync(AutoRevealerToggle.IsOn);
    }

    private async void OnOnlineUpdateClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel.IsUpdating) return;
        await ViewModel.OnlineUpdateAsync();
    }

    private async void OnLocalUpdateClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel.IsUpdating) return;

        var picker = new FileOpenPicker
        {
            ViewMode = PickerViewMode.Thumbnail,
            SuggestedStartLocation = PickerLocationId.Downloads,
        };
        picker.FileTypeFilter.Add(".zip");
        InitializeWithWindow.Initialize(picker, global::SEGAio.App.WindowHandle);
        var file = await picker.PickSingleFileAsync();
        if (file is null) return;

        await ViewModel.LocalUpdateAsync(file.Path);
    }

    private async void OnResetSegatoolsClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel.IsUpdating) return;
        if (await ViewModel.ResetSegatoolsAsync())
        {
            SegatoolsExpander.IsExpanded = false;
        }
    }

    private async void OnCheckChuniioClick(object sender, RoutedEventArgs e) =>
        await ViewModel.CheckChuniioUpdateAsync();


    private void OnGiteaClick(object sender, RoutedEventArgs e) =>
        OpenUrl("https://gitea.tendokyu.moe/TeamTofuShop/segatools");

    private void OnGitHubClick(object sender, RoutedEventArgs e) =>
        OpenUrl("https://github.com/Ra1nify/SEGAio");

    private void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            ShowInfo(InfoBarSeverity.Error, "打开链接失败", ex.Message);
        }
    }

    private void OnOpenFolderClick(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(ViewModel.DataDir);
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{ViewModel.DataDir}\"",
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
