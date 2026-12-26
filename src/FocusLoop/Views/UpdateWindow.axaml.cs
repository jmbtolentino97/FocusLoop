using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;

namespace FocusLoop.Views;

public sealed partial class UpdateWindow : Window
{
    // Below the main window's header, and high enough to leave its start button free in every design.
    private const int TopOffset = 84;

    private bool _isWithdrawn;
    private bool _isClosedByUser;

    public UpdateWindow()
    {
        InitializeComponent();
    }

    /// <summary>Raised when the user closed the window without choosing, rather than the app removing it.</summary>
    public event EventHandler? ClosedByUser;

    /// <summary>Places the window over the main one, without running off the side of the screen.</summary>
    public void PlaceOver(Window main)
    {
        var scaling = main.RenderScaling;
        var width = (int)Math.Ceiling(Width * scaling);
        var x = main.Position.X + (int)((main.Width - Width) / 2 * scaling);
        if (main.Screens.ScreenFromWindow(main)?.WorkingArea is { } area)
            x = Math.Max(area.X, Math.Min(x, area.Right - width));
        Position = new PixelPoint(x, main.Position.Y + (int)(TopOffset * scaling));
    }

    /// <summary>Removes the window because the user has decided, or because this isn't the moment to ask.</summary>
    public void Withdraw()
    {
        _isWithdrawn = true;
        Close();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key == Key.Escape && !e.Handled)
            Close();
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        _isClosedByUser = !_isWithdrawn && e.CloseReason == WindowCloseReason.WindowClosing;
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        if (_isClosedByUser)
            ClosedByUser?.Invoke(this, EventArgs.Empty);
    }
}
