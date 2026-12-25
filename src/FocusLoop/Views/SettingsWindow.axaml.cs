using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using FocusLoop.ViewModels;

namespace FocusLoop.Views;

/// <summary>Modal settings dialog. Changes apply as they are made, so closing it is all that's left to do.</summary>
public sealed partial class SettingsWindow : Window
{
    public SettingsWindow()
    {
        InitializeComponent();
        // The form scrolls rather than running off a small screen.
        Opened += (_, _) =>
        {
            DoneButton.Focus(); // Keys only arrive once something in the window has focus, and Esc should work straight away.
            if (Screens.ScreenFromWindow(this) is { } screen)
                MaxHeight = screen.WorkingArea.Height / screen.Scaling - 48;
        };
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key == Key.Escape && !e.Handled)
            CloseAfterCommitting();
    }

    private void OnDoneClicked(object? sender, RoutedEventArgs e) => CloseAfterCommitting();

    /// <summary>Moving focus away commits a value that is still being typed.</summary>
    private void CloseAfterCommitting()
    {
        DoneButton.Focus();
        Close();
    }

    protected override void OnClosed(EventArgs e)
    {
        (DataContext as SettingsViewModel)?.Flush();
        base.OnClosed(e);
    }
}
