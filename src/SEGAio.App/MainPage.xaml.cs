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
            "launcher" => typeof(LauncherPlaceholderPage),
            "config" => typeof(ConfigPrototypePage),
            "revealer" => typeof(RevealerPage),
            _ => typeof(SettingsPage),
        };
        if (ContentFrame.CurrentSourcePageType != pageType)
        {
            ContentFrame.Navigate(pageType);
        }
    }
}
