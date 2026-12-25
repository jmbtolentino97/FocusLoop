using Avalonia;
using Avalonia.Controls;
using FocusLoop.Services;
using FocusLoop.Views.Faces;

namespace FocusLoop.Views;

public sealed partial class BreakWindow : Window
{
    // A window manager can drop a full-screen request made while a window is still appearing, and the whole point of
    // this window is that it covers the screen. So keep asking until it really does.
    private static readonly TimeSpan ConfirmInterval = TimeSpan.FromMilliseconds(100);
    private const int ConfirmAttempts = 20;

    private bool _isEnding;

    public BreakWindow()
    {
        InitializeComponent();
        ShowCurrentDesign();
        ThemeService.DesignChanged += OnDesignChanged;
        Opened += OnOpened;
    }

    /// <summary>Raised when the user closed this window (Alt+F4), rather than the break ending.</summary>
    public event EventHandler? ClosedByUser;

    /// <summary>Closes the window because the break is over.</summary>
    public void EndBreak()
    {
        _isEnding = true;
        Close();
    }

    private void OnDesignChanged(object? sender, EventArgs e) => ShowCurrentDesign();

    private void ShowCurrentDesign()
    {
        var face = FaceFactory.Create(ThemeService.Design);
        if (ThemeService.Design == AppDesign.Tide)
        {
            Content = face; // A poster bleeds to the edges, so it simply fills the screen.
            return;
        }

        // These layouts are composed objects, so they grow as a whole and stay centred.
        var size = FaceFactory.NormalSize(ThemeService.Design);
        face.Width = size.Width;
        face.Height = size.Height;
        Content = new Viewbox { Child = face };
    }

    private async void OnOpened(object? sender, EventArgs e)
    {
        for (var i = 0; i < ConfirmAttempts && !_isEnding && !CoversScreen(); i++)
        {
            await Task.Delay(ConfirmInterval);
            if (!_isEnding && !CoversScreen())
            {
                WindowState = WindowState.Normal;
                WindowState = WindowState.FullScreen;
                Topmost = false;
                Topmost = true;
            }
        }
    }

    private bool CoversScreen()
    {
        if ((Screens.ScreenFromWindow(this) ?? Screens.Primary) is not { } screen)
            return true;
        var covered = PixelSize.FromSize(ClientSize, screen.Scaling);
        return covered.Width >= screen.Bounds.Width && covered.Height >= screen.Bounds.Height;
    }

    protected override void OnClosed(EventArgs e)
    {
        ThemeService.DesignChanged -= OnDesignChanged;
        base.OnClosed(e);
        if (!_isEnding)
            ClosedByUser?.Invoke(this, EventArgs.Empty);
    }
}
