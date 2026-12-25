using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform;
using FocusLoop.Controls;
using FocusLoop.Services;

namespace FocusLoop.Views;

public sealed partial class BreakNoticeWindow : Window
{
    // In device-independent pixels.
    private const int Thickness = 12;
    private const int LabelWidth = 250;
    private const int LabelHeight = 36;

    public BreakNoticeWindow()
    {
        InitializeComponent();
    }

    /// <summary>Raised if this window turns out to get in the way. Carries nothing more than the fact: the reason is printed.</summary>
    public event EventHandler? Unusable;

    /// <summary>
    /// Lays this window along one edge of the given screen. Returns false if it can't be made to ignore the mouse, in
    /// which case it mustn't be shown.
    /// </summary>
    public bool TryPrepare(Screen screen, ScreenEdge edge)
    {
        // The usable area rather than the whole screen, so the line runs around the work and not across a taskbar.
        var bounds = screen.WorkingArea;
        var depth = (int)Math.Ceiling(Thickness * screen.Scaling);
        var area = edge switch
        {
            ScreenEdge.Top => new PixelRect(bounds.X, bounds.Y, bounds.Width, depth),
            ScreenEdge.Bottom => new PixelRect(bounds.X, bounds.Bottom - depth, bounds.Width, depth),
            ScreenEdge.Left => new PixelRect(bounds.X, bounds.Y, depth, bounds.Height),
            _ => new PixelRect(bounds.Right - depth, bounds.Y, depth, bounds.Height),
        };

        Position = area.Position;
        Width = area.Width / screen.Scaling;
        Height = area.Height / screen.Scaling;
        return ClickThrough.TryEnable(this);
    }

    /// <summary>Hangs this window from the middle of the top line, as the label. It has to take clicks, for its button.</summary>
    public void PrepareLabel(Screen screen)
    {
        var bounds = screen.WorkingArea;
        var width = (int)Math.Ceiling(LabelWidth * screen.Scaling);

        Position = new PixelPoint(bounds.X + (bounds.Width - width) / 2, bounds.Y + (int)Math.Ceiling(Thickness * screen.Scaling));
        Width = LabelWidth;
        Height = LabelHeight;
        Glow.IsVisible = false;
        Label.IsVisible = true;
    }

    /// <summary>
    /// A click landing on a line means click-through isn't working on this system, so the notice is intercepting the
    /// user's clicks, which is worse than having no notice at all. Only a click counts: a pointer event alone can be
    /// spurious. The label is meant to be clicked.
    /// </summary>
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (Label.IsVisible)
            return;
        Console.Error.WriteLine("Focus Loop: the break notice received a click, so click-through isn't working. Turning the notice off.");
        Unusable?.Invoke(this, EventArgs.Empty);
    }
}
