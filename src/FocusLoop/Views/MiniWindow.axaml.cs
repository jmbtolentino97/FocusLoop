using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform;
using FocusLoop.Services;
using FocusLoop.ViewModels;

namespace FocusLoop.Views;

/// <summary>
/// Borderless, always-on-top mini timer. Drag it to move; double-click (or use the context menu) to return
/// to the full window. While it is open, the main window is hidden, so it is the app's only window.
/// </summary>
public sealed partial class MiniWindow : Window
{
    private const int ScreenMargin = 16;

    // Set on the second press of a double-click; the expand happens on release (see OnPointerReleased).
    private bool _expandOnRelease;

    public MiniWindow()
    {
        InitializeComponent();
        ApplyDesignClass();
        ThemeService.DesignChanged += OnDesignChanged;
    }

    private void OnDesignChanged(object? sender, EventArgs e) => ApplyDesignClass();

    private void ApplyDesignClass()
    {
        Classes.Set("tide", ThemeService.Design == AppDesign.Tide);
        Classes.Set("instrument", ThemeService.Design == AppDesign.Instrument);
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        LastPosition = Position;
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        ThemeService.DesignChanged -= OnDesignChanged;
        base.OnClosed(e);
    }

    /// <summary>Raised when the user asks to return to the full window.</summary>
    public event EventHandler? ExpandRequested;

    /// <summary>Where the window was when it closed. A closed window no longer reports its position.</summary>
    public PixelPoint? LastPosition { get; private set; }

    /// <summary>Raised when the user asks to exit the application.</summary>
    public event EventHandler? QuitRequested;

    /// <summary>
    /// Shows the window again after it was hidden. Window managers can forget a hidden window's flags, so they are
    /// re-asserted. Setting a property to its current value would do nothing, so the taskbar one is toggled.
    /// </summary>
    public void Reappear()
    {
        var position = Position;
        Show();
        Position = position;
        AlwaysOnTop.Reassert(this);
        ShowInTaskbar = true;
        ShowInTaskbar = false;
    }

    /// <summary>Places the window in the top-right corner of the given screen's working area.</summary>
    public void PlaceTopRight(Screen? screen)
    {
        if (screen is null)
            return;
        var area = screen.WorkingArea;
        var width = (int)Math.Ceiling(Width * screen.Scaling);
        Position = new PixelPoint(area.Right - width - ScreenMargin, area.Y + ScreenMargin);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        // Buttons mark their presses handled, so this only fires on the card itself.
        if (e.Handled || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;

        if (e.ClickCount >= 2)
            _expandOnRelease = true;
        else
            BeginMoveDrag(e);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        // Closing this window mid-press would leave the press unfinished, and the main window would then
        // swallow its next click. So expand only once the double-click's button is released.
        if (_expandOnRelease)
        {
            _expandOnRelease = false;
            ExpandRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// Offers to skip the current phase. That stays the same for as long as the menu is open, even if the phase ends by
    /// itself meanwhile: a click meant for a session that just ended mustn't skip the break after it.
    /// </summary>
    private void OnMenuOpening(object? sender, CancelEventArgs e)
    {
        if (DataContext is not MainViewModel viewModel)
            return;
        SkipItem.Header = viewModel.SkipTip;
        SkipItem.Command = viewModel.IsFocusPhase ? viewModel.SkipFocusCommand : viewModel.SkipBreakCommand;
        SkipItem.IsEnabled = viewModel.CanSkipFromMenu;
    }

    private void OnExpandClicked(object? sender, RoutedEventArgs e) => ExpandRequested?.Invoke(this, EventArgs.Empty);

    private void OnQuitClicked(object? sender, RoutedEventArgs e) => QuitRequested?.Invoke(this, EventArgs.Empty);
}
