using System.ComponentModel;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using SEGAio.ViewModels;

namespace SEGAio.Pages;

/// <summary>
/// 启动器页（移植自 Flutter 版 lib/pages/launcher.dart 布局）：项目卡 + MAIN/SAT 行 +
/// 终端配色日志面板；启动确认弹窗与首次数据 InfoBar 在本页，业务状态机在 LauncherViewModel。
/// 本页设 NavigationCacheMode=Required，软导航到 Revealer 页往返不丢运行态与日志。
/// </summary>
public sealed partial class LauncherPage : Page
{
    private readonly LauncherViewModel _viewModel = new(DataPaths.DataDir, DispatcherQueue.GetForCurrentThread());
    private DispatcherTimer? _navTimer;
    private bool _initialized;

    public LauncherPage()
    {
        _viewModel.ConfirmLaunchAsync = ShowLaunchConfirmAsync;
        _viewModel.FirstDataArrived += OnFirstDataArrived;
        _viewModel.RevealerMatchFailed += _ =>
            ShowInfo(InfoBarSeverity.Error, "Revealer", "无法从 IO DLL 文件名匹配 Revealer 类型，本次不启动 Revealer");
        _viewModel.LaunchScriptMissing += (run, expected) =>
            ShowInfo(InfoBarSeverity.Warning, "未找到启动脚本", $"未找到 {expected}（{run.Project.Name}）");
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        InitializeComponent();
        Loaded += OnLoaded;
        SizeChanged += OnSizeChanged;
        ActualThemeChanged += OnActualThemeChanged;
    }

    public LauncherViewModel ViewModel => _viewModel;

    /// <summary>空状态「创建第一个配置」的导航回调，等待主代理在壳子（MainPage）接线到配置页。</summary>
    public Action? RequestNavigateToConfig { get; set; }

    /// <summary>伴随 Revealer 首数据到达后的软导航回调（InfoBar「查看」或 5 秒到期），等待主代理在壳子接线到 Revealer 页。</summary>
    public Action? RequestNavigateToRevealer { get; set; }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            UpdateEmptyVisibility();
            _viewModel.SetViewportHeight(ActualHeight);
            _viewModel.RefreshThemeBrushes(ResolveIsDark());
            if (!_initialized)
            {
                _initialized = true;
                await _viewModel.InitializeAsync();
                UpdateEmptyVisibility();
            }
        }
        catch
        {
            // 初始化失败不阻塞空状态渲染
        }
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        _viewModel.SetViewportHeight(e.NewSize.Height);
    }

    private void OnActualThemeChanged(FrameworkElement sender, object args)
    {
        _viewModel.RefreshThemeBrushes(ResolveIsDark());
    }

    private bool ResolveIsDark()
    {
        if (ActualTheme == ElementTheme.Dark) return true;
        if (ActualTheme == ElementTheme.Light) return false;
        try
        {
            return Application.Current.RequestedTheme == ApplicationTheme.Dark;
        }
        catch
        {
            return false;
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LauncherViewModel.IsEmpty))
        {
            UpdateEmptyVisibility();
        }
    }

    private void UpdateEmptyVisibility()
    {
        var empty = _viewModel.IsEmpty;
        EmptyPanel.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        ProjectsScroll.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnCreateFirstConfigClick(object sender, RoutedEventArgs e)
    {
        RequestNavigateToConfig?.Invoke();
    }

    /// <summary>启动确认弹窗：bat 路径文本 + 自动启动 Revealer / 静默启动不再提示（初值 effective），取消返回 null。</summary>
    private async Task<LaunchConfirmResult?> ShowLaunchConfirmAsync(LaunchConfirmRequest request)
    {
        var autoBox = new CheckBox
        {
            Content = "自动启动 Revealer（立即开始读取，检测到输入数据后切换到 Revealer 页）",
            IsChecked = request.EffectiveAutoRevealer,
        };
        var silentBox = new CheckBox
        {
            Content = "静默启动（以后不再弹出此确认）",
            IsChecked = request.EffectiveSilentLaunch,
        };

        var panel = new StackPanel { Spacing = 12 };
        panel.Children.Add(new TextBlock { Text = request.BatPath, TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(autoBox);
        panel.Children.Add(silentBox);

        var dialog = new ContentDialog
        {
            Title = "启动确认",
            Content = panel,
            PrimaryButtonText = "启动",
            CloseButtonText = "取消",
            XamlRoot = XamlRoot,
        };
        var result = await dialog.ShowAsync();
        return result == ContentDialogResult.Primary
            ? new LaunchConfirmResult(autoBox.IsChecked == true, silentBox.IsChecked == true)
            : null;
    }

    private void OnFirstDataArrived(LauncherRunState run)
    {
        ShowInfo(InfoBarSeverity.Informational, "Revealer 已开始读取", "5 秒后切换到 Revealer 页", showViewAction: true);
        CancelNavTimer();
        _navTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _navTimer.Tick += OnNavTimerTick;
        _navTimer.Start();
    }

    private void OnNavTimerTick(object? sender, object e)
    {
        CancelNavTimer();
        RequestNavigateToRevealer?.Invoke();
    }

    private void OnInfoBarClosed(InfoBar sender, object args)
    {
        CancelNavTimer();
    }

    private void CancelNavTimer()
    {
        if (_navTimer is null) return;
        _navTimer.Tick -= OnNavTimerTick;
        _navTimer.Stop();
        _navTimer = null;
    }

    private void ShowInfo(InfoBarSeverity severity, string title, string message, bool showViewAction = false)
    {
        PageInfoBar.Severity = severity;
        PageInfoBar.Title = title;
        PageInfoBar.Message = message;
        if (showViewAction)
        {
            var viewButton = new Button { Content = "查看" };
            viewButton.Click += (_, _) =>
            {
                CancelNavTimer();
                PageInfoBar.IsOpen = false;
                RequestNavigateToRevealer?.Invoke();
            };
            PageInfoBar.ActionButton = viewButton;
        }
        else
        {
            PageInfoBar.ActionButton = null;
        }
        PageInfoBar.IsOpen = true;
    }
}
