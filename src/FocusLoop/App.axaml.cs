using System.Reflection;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using FocusLoop.Core;
using FocusLoop.Notifications;
using FocusLoop.Services;
using FocusLoop.ViewModels;
using FocusLoop.Views;

namespace FocusLoop;

public sealed partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var store = SettingsStore.CreateDefault();
            UpdateInstaller.RemoveDownloads();
            var viewModel = new MainViewModel(store, store.CreateActivityLog(), Notifier.CreateDefault(), CreateUpdater(), TimeProvider.System,
                ScreenLock.IsLocked);
            ThemeService.Apply(viewModel.Settings.Theme);
            ThemeService.Apply(viewModel.Settings.Design);
            desktop.MainWindow = new MainWindow { DataContext = viewModel };
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static AppUpdater CreateUpdater()
    {
        // Both come from FocusLoop.csproj.
        var assembly = typeof(App).Assembly;
        var version = assembly.GetName().Version ?? new Version(0, 0, 0);
        var feed = assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(item => item.Key == "UpdateFeed").Value!;

        var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd($"FocusLoop/{version.ToString(3)}"); // GitHub refuses requests without one.
        return new AppUpdater(version, new GitHubReleaseFeed(http, new Uri(feed)), new UpdateInstaller());
    }
}
