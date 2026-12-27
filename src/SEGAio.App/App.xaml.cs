using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using SEGAio.Core.Services;
using SEGAio.ViewModels;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace SEGAio;

/// <summary>
/// Provides application-specific behavior to supplement the default Application class.
/// </summary>
public partial class App : Application
{
    /// <summary>
    /// The main application window. Use <c>App.Window</c> from any class that needs
    /// the window reference (for dialogs, pickers, interop, etc.).
    /// </summary>
    public static Window Window { get; private set; } = null!;

    /// <summary>
    /// The UI thread dispatcher. Use <c>App.DispatcherQueue</c> to marshal calls
    /// to the UI thread. Fully qualified to avoid CS0104 ambiguity with
    /// <see cref="Windows.System.DispatcherQueue"/>.
    /// </summary>
    public static Microsoft.UI.Dispatching.DispatcherQueue DispatcherQueue { get; private set; } = null!;

    /// <summary>
    /// The native window handle (HWND). Use for file pickers,
    /// <c>DataTransferManager</c>, and any WinRT interop that requires
    /// <c>InitializeWithWindow</c>.
    /// </summary>
    public static nint WindowHandle =>
        WinRT.Interop.WindowNative.GetWindowHandle(Window);

    /// <summary>
    /// Initializes the singleton application object.
    /// </summary>
    public App()
    {
        InitializeComponent();
        UnhandledException += (_, e) => WriteCrash(e.Exception);
        Services = BuildServices();
    }

    public static IServiceProvider Services { get; private set; } = null!;

    private static IServiceProvider BuildServices()
    {
        var services = new ServiceCollection();
        services.AddSingleton(ProjectStore.Instance);
        services.AddSingleton<RevealerViewModel>(_ => new RevealerViewModel(DispatcherQueue!));
        services.AddTransient(sp => new LauncherViewModel(
            sp.GetRequiredService<ProjectStore>(),
            DataPaths.DataDir,
            DispatcherQueue,
            sp.GetRequiredService<RevealerViewModel>()));
        services.AddTransient(sp => new ConfigViewModel(
            sp.GetRequiredService<ProjectStore>(),
            DataPaths.DataDir,
            DispatcherQueue!));
        services.AddTransient(_ => new SettingsViewModel(DataPaths.DataDir, DispatcherQueue!));
        services.AddTransient<Pages.LauncherPage>();
        services.AddTransient<Pages.ConfigPage>();
        services.AddTransient<Pages.RevealerPage>();
        services.AddTransient<Pages.SettingsPage>();
        return services.BuildServiceProvider();
    }

    private static void WriteCrash(Exception ex)
    {
        foreach (var dir in new[]
        {
            Path.Combine(DataPaths.DataDir, "logs"),
            Path.GetTempPath(),
        })
        {
            try
            {
                Directory.CreateDirectory(dir);
                File.WriteAllText(
                    Path.Combine(dir, $"crash-{DateTime.Now:yyyyMMdd-HHmmss}.log"),
                    ex.ToString());
                return;
            }
            catch
            {
            }
        }
    }

    /// <summary>
    /// Invoked when the application is launched.
    /// </summary>
    /// <param name="args">Details about the launch request and process.</param>
    protected override void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
    {
        try
        {
            DispatcherQueue = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
            Window = new MainWindow();
            Window.Activate();
        }
        catch (Exception ex)
        {
            WriteCrash(ex);
            throw;
        }
    }
}

/// <summary>
/// </summary>
public static class DataPaths
{
    public static string DataDir { get; } = ResolveDataDir();

    private static string ResolveDataDir()
    {
        try
        {
            return Windows.Storage.ApplicationData.Current.LocalFolder.Path;
        }
        catch
        {
            return Path.Combine(AppContext.BaseDirectory, "data");
        }
    }
}
