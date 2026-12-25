using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace FocusLoop.Views;

public sealed partial class StatisticsWindow : Window
{
    public StatisticsWindow()
    {
        InitializeComponent();
        // Taller than a small screen otherwise; the activity list gives way first.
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
            Close();
    }

    private void OnDoneClicked(object? sender, RoutedEventArgs e) => Close();
}
