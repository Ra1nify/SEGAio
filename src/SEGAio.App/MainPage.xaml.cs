using Microsoft.UI.Xaml.Controls;
using SEGAio.Pages;
using SEGAio.ViewModels;

namespace SEGAio;

/// <summary>
/// 应用壳：NavigationView（默认选中设置页，与 Flutter 版一致）+ 底部状态栏。
/// </summary>
public sealed partial class MainPage : Page
{
    public RevealerViewModel RevealerVm => RevealerViewModel.Shared;

    public MainPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        ContentFrame.Navigated += OnFrameNavigated;
    }

    /// <summary>页面创建后接线跨页导航回调（启动器空状态/伴随跳转）。</summary>
    private void OnFrameNavigated(object sender, Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
    {
        if (e.Content is LauncherPage launcher)
        {
            launcher.RequestNavigateToConfig = () => SelectNavItem("config");
            launcher.RequestNavigateToRevealer = () => SelectNavItem("revealer");
        }
    }

    private void SelectNavItem(string tag)
    {
        foreach (var item in NavView.MenuItems.OfType<NavigationViewItem>())
        {
            if (item.Tag as string == tag) { NavView.SelectedItem = item; return; }
        }
        foreach (var item in NavView.FooterMenuItems.OfType<NavigationViewItem>())
        {
            if (item.Tag as string == tag) { NavView.SelectedItem = item; return; }
        }
    }

    private void OnLoaded(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        NavView.SelectedItem = SettingsNavItem;
        ContentFrame.Navigate(typeof(SettingsPage));
    }

    private void OnNavSelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is not NavigationViewItem item) return;
        var pageType = (item.Tag as string) switch
        {
            "launcher" => typeof(LauncherPage),
            "config" => typeof(ConfigPage),
            "revealer" => typeof(RevealerPage),
            _ => typeof(SettingsPage),
        };
        if (ContentFrame.CurrentSourcePageType != pageType)
        {
            ContentFrame.Navigate(pageType);
        }
    }
}
