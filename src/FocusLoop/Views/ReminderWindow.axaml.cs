using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform;
using Avalonia.Threading;
using FocusLoop.Services;

namespace FocusLoop.Views;

/// <summary>
/// Always-on-top banner shown while the timer has been forgotten. It never times out: it stays until the user closes it
/// or the main window calls <see cref="Withdraw"/>. It doesn't take focus, so it can't swallow whatever the user is typing.
/// </summary>
public sealed partial class ReminderWindow : Window
{
    private const int ScreenMargin = 16;
    private const int FlashCount = 6; // Three on/off cycles.
    private static readonly TimeSpan FlashInterval = TimeSpan.FromMilliseconds(500);

    // Swaps classes at a walking pace instead of animating, so a banner left up for hours costs next to nothing.
    private readonly DispatcherTimer _flashTimer = new() { Interval = FlashInterval };
    private int _flashesLeft;
    private bool _isWithdrawn;

    // Set on the second press of a double-click; the request is made on release (see OnPointerReleased).
    private bool _openOnRelease;

    public ReminderWindow()
    {
        InitializeComponent();
        _flashTimer.Tick += (_, _) => Flash();
    }

    /// <summary>Raised when the user chose to close the banner, by any means, rather than the app removing it.</summary>
    public event EventHandler? ClosedByUser;

    /// <summary>Raised when the user double-clicks the banner to open the main window.</summary>
    public event EventHandler? OpenRequested;

    public void PlaceTopCenter(Screen? screen)
    {
        if (screen is null)
            return;
        var area = screen.WorkingArea;
        var width = (int)Math.Ceiling(Width * screen.Scaling);
        Position = new PixelPoint(area.X + (area.Width - width) / 2, area.Y + ScreenMargin);
    }

    /// <summary>Flashes the banner and puts it back on top, in case something else has covered it since.</summary>
    public void DrawAttention()
    {
        AlwaysOnTop.Reassert(this);
        _flashesLeft = FlashCount;
        _flashTimer.Start();
        Flash();
    }

    /// <summary>Removes the banner because it no longer applies, or has to wait. Doesn't count as the user closing it.</summary>
    public void Withdraw()
    {
        _isWithdrawn = true;
        Close();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        // Buttons mark their presses handled, so this only fires on the banner itself.
        if (!e.Handled && e.ClickCount >= 2 && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            _openOnRelease = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        // Opening the main window removes this banner, and closing a window mid-press would leave the press
        // unfinished, making the main window swallow its next click. So wait for the button to come up.
        if (_openOnRelease)
        {
            _openOnRelease = false;
            OpenRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    private void OnCloseClicked(object? sender, RoutedEventArgs e) => Close();

    private void Flash()
    {
        _flashesLeft--;
        Classes.Set("flash", _flashesLeft > 0 && _flashesLeft % 2 == 1);
        if (_flashesLeft <= 0)
            _flashTimer.Stop();
    }

    protected override void OnClosed(EventArgs e)
    {
        _flashTimer.Stop();
        base.OnClosed(e);
        if (!_isWithdrawn)
            ClosedByUser?.Invoke(this, EventArgs.Empty);
    }
}
