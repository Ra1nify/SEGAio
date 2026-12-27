using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using SEGAio.Pages;
using SEGAio.ViewModels;

namespace SEGAio;

/// <summary>
/// </summary>
public sealed partial class MainPage : Page
{
    public RevealerViewModel RevealerVm { get; }

    private readonly Dictionary<string, Page> _pages = new(StringComparer.Ordinal);

    public MainPage()
    {
        RevealerVm = App.Services.GetRequiredService<RevealerViewModel>();
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        SEGAio.Core.Services.ProjectStore.Instance.Changed += OnProjectsChanged;
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        SEGAio.Core.Services.ProjectStore.Instance.Changed -= OnProjectsChanged;
    }

    private void OnProjectsChanged(object? sender, EventArgs e) => UpdateProjectCount();

    private void UpdateProjectCount()
    {
        var count = SEGAio.Core.Services.ProjectStore.Instance.Projects.Count;
        ProjectCountText.Text = $"项目: {count}";
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        UpdateProjectCount();
        SelectNavItem("settings");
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

    private void OnNavSelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is not NavigationViewItem item) return;
        ShowPage(item.Tag as string ?? "settings");
    }

    private void ShowPage(string tag)
    {
        if (!_pages.TryGetValue(tag, out var page))
        {
            page = tag switch
            {
                "launcher" => CreateLauncherPage(),
                "config" => App.Services.GetRequiredService<ConfigPage>(),
                "revealer" => App.Services.GetRequiredService<RevealerPage>(),
                _ => App.Services.GetRequiredService<SettingsPage>(),
            };
            _pages[tag] = page;
        }
        ContentHost.Content = page;
    }

    private LauncherPage CreateLauncherPage()
    {
        var page = App.Services.GetRequiredService<LauncherPage>();
        page.RequestNavigateToConfig = () => SelectNavItem("config");
        page.RequestNavigateToRevealer = () => SelectNavItem("revealer");
        return page;
    }
}
