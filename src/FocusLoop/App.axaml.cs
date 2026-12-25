using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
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
            var viewModel = new MainViewModel(store, store.CreateActivityLog(), Notifier.CreateDefault(), TimeProvider.System);
            ThemeService.Apply(viewModel.Settings.Theme);
            ThemeService.Apply(viewModel.Settings.Design);
            desktop.MainWindow = new MainWindow { DataContext = viewModel };
        }

        base.OnFrameworkInitializationCompleted();
    }
}
