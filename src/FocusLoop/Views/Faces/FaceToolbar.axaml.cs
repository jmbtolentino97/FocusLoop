using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Interactivity;
using FocusLoop.Services;

namespace FocusLoop.Views.Faces;

public sealed partial class FaceToolbar : UserControl
{
    public FaceToolbar()
    {
        InitializeComponent();
    }

    // Not simply this toolbar's own window: it also appears in the full-screen break window.
    private static MainWindow? Owner =>
        (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow as MainWindow;

    private void OnThemeMenuOpening(object? sender, EventArgs e)
    {
        ClassicItem.IsChecked = ThemeService.Design == AppDesign.Classic;
        TideItem.IsChecked = ThemeService.Design == AppDesign.Tide;
        InstrumentItem.IsChecked = ThemeService.Design == AppDesign.Instrument;
    }

    private void OnClassicClicked(object? sender, RoutedEventArgs e) => Owner?.ChooseDesign(AppDesign.Classic);
    private void OnTideClicked(object? sender, RoutedEventArgs e) => Owner?.ChooseDesign(AppDesign.Tide);
    private void OnInstrumentClicked(object? sender, RoutedEventArgs e) => Owner?.ChooseDesign(AppDesign.Instrument);
    private void OnMiniTimerClicked(object? sender, RoutedEventArgs e) => Owner?.OpenMiniTimer();
    private void OnStatisticsClicked(object? sender, RoutedEventArgs e) => Owner?.OpenStatistics();
    private void OnSettingsClicked(object? sender, RoutedEventArgs e) => Owner?.OpenSettings();
}
