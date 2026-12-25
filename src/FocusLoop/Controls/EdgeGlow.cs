using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace FocusLoop.Controls;

public enum ScreenEdge
{
    Top,
    Bottom,
    Left,
    Right,
}

/// <summary>
/// A solid line of light that brightens with <see cref="Intensity"/>, from a dim tint of <see cref="GlowColor"/> to the
/// colour itself. Always fully opaque: transparent windows can render black on some desktops.
/// </summary>
public sealed class EdgeGlow : Control
{
    private const double DimAmount = 0.35; // How much of the colour shows at the very start.
    private static readonly Color Neutral = Color.FromRgb(128, 128, 128); // Sits quietly on light and dark screens alike.

    public static readonly StyledProperty<double> IntensityProperty =
        AvaloniaProperty.Register<EdgeGlow, double>(nameof(Intensity));

    public static readonly StyledProperty<Color> GlowColorProperty =
        AvaloniaProperty.Register<EdgeGlow, Color>(nameof(GlowColor));

    static EdgeGlow()
    {
        AffectsRender<EdgeGlow>(IntensityProperty, GlowColorProperty);
    }

    /// <summary>0 is at its dimmest, 1 is the full colour.</summary>
    public double Intensity { get => GetValue(IntensityProperty); set => SetValue(IntensityProperty, value); }
    public Color GlowColor { get => GetValue(GlowColorProperty); set => SetValue(GlowColorProperty, value); }

    public override void Render(DrawingContext context)
    {
        var amount = DimAmount + (1 - DimAmount) * Math.Clamp(Intensity, 0, 1);
        var color = Color.FromRgb(Mix(Neutral.R, GlowColor.R, amount), Mix(Neutral.G, GlowColor.G, amount), Mix(Neutral.B, GlowColor.B, amount));
        context.FillRectangle(new SolidColorBrush(color), new Rect(Bounds.Size));
    }

    private static byte Mix(byte from, byte to, double amount) => (byte)Math.Round(from + (to - from) * amount);
}
