using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace FocusLoop.Controls;

/// <summary>
/// A graduated timer dial. One full turn is exactly the phase's length, so every phase starts with a full wedge and
/// the hand at 12 o'clock, and the hand rides the wedge's shrinking edge back round to 12 as time runs out.
/// <see cref="Compact"/> draws without numerals for small sizes.
/// </summary>
public sealed class DialGauge : Control
{
    private const double NumeralSize = 13;

    // Below two minutes the numerals count seconds; from there on, minutes.
    private const int SecondsUnitLimit = 120;

    // A numeral this close (as a fraction of a numeral gap) before the end of the turn would collide with the 0.
    private const double MinFinalGap = 0.5;

    /// <summary>Gap between numerals in seconds, and the tick marks per gap.</summary>
    private readonly record struct Graduation(int Step, int TicksPerStep);

    private const int MaxNumerals = 12;

    private static readonly Graduation[] SecondSteps =
        [new(1, 5), new(2, 2), new(5, 5), new(10, 5), new(15, 3), new(30, 3)];

    private static readonly Graduation[] MinuteSteps =
        [new(60, 6), new(2 * 60, 2), new(5 * 60, 5), new(10 * 60, 5), new(15 * 60, 3), new(30 * 60, 3), new(60 * 60, 4), new(120 * 60, 4)];

    public static readonly StyledProperty<double> RemainingSecondsProperty =
        AvaloniaProperty.Register<DialGauge, double>(nameof(RemainingSeconds));

    public static readonly StyledProperty<double> PhaseSecondsProperty =
        AvaloniaProperty.Register<DialGauge, double>(nameof(PhaseSeconds));

    public static readonly StyledProperty<bool> CompactProperty =
        AvaloniaProperty.Register<DialGauge, bool>(nameof(Compact));

    public static readonly StyledProperty<bool> IsPausedProperty =
        AvaloniaProperty.Register<DialGauge, bool>(nameof(IsPaused));

    public static readonly StyledProperty<IBrush?> FaceBrushProperty =
        AvaloniaProperty.Register<DialGauge, IBrush?>(nameof(FaceBrush));

    public static readonly StyledProperty<IBrush?> InkBrushProperty =
        AvaloniaProperty.Register<DialGauge, IBrush?>(nameof(InkBrush));

    public static readonly StyledProperty<IBrush?> WedgeBrushProperty =
        AvaloniaProperty.Register<DialGauge, IBrush?>(nameof(WedgeBrush));

    public static readonly StyledProperty<IBrush?> NeedleBrushProperty =
        AvaloniaProperty.Register<DialGauge, IBrush?>(nameof(NeedleBrush));

    public static readonly StyledProperty<FontFamily> FontFamilyProperty =
        TextElement.FontFamilyProperty.AddOwner<DialGauge>();

    private readonly EasedValue _fraction;

    static DialGauge()
    {
        AffectsRender<DialGauge>(CompactProperty, IsPausedProperty, FaceBrushProperty, InkBrushProperty,
            WedgeBrushProperty, NeedleBrushProperty, FontFamilyProperty);
    }

    public DialGauge()
    {
        _fraction = new EasedValue(InvalidateVisual);
    }

    public double RemainingSeconds { get => GetValue(RemainingSecondsProperty); set => SetValue(RemainingSecondsProperty, value); }
    public double PhaseSeconds { get => GetValue(PhaseSecondsProperty); set => SetValue(PhaseSecondsProperty, value); }
    public bool Compact { get => GetValue(CompactProperty); set => SetValue(CompactProperty, value); }
    public bool IsPaused { get => GetValue(IsPausedProperty); set => SetValue(IsPausedProperty, value); }
    public IBrush? FaceBrush { get => GetValue(FaceBrushProperty); set => SetValue(FaceBrushProperty, value); }
    public IBrush? InkBrush { get => GetValue(InkBrushProperty); set => SetValue(InkBrushProperty, value); }
    public IBrush? WedgeBrush { get => GetValue(WedgeBrushProperty); set => SetValue(WedgeBrushProperty, value); }
    public IBrush? NeedleBrush { get => GetValue(NeedleBrushProperty); set => SetValue(NeedleBrushProperty, value); }
    public FontFamily FontFamily { get => GetValue(FontFamilyProperty); set => SetValue(FontFamilyProperty, value); }

    /// <summary>Seconds represented by one full turn of the dial.</summary>
    private double TurnSeconds => Math.Max(1, PhaseSeconds);

    private bool CountsSeconds => TurnSeconds < SecondsUnitLimit;

    /// <summary>The finest graduation that keeps the numerals readable.</summary>
    private Graduation CurrentGraduation
    {
        get
        {
            var steps = CountsSeconds ? SecondSteps : MinuteSteps;
            foreach (var step in steps)
            {
                if (TurnSeconds / step.Step <= MaxNumerals)
                    return step;
            }
            return steps[^1];
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == RemainingSecondsProperty || change.Property == PhaseSecondsProperty)
        {
            var fraction = Math.Clamp(RemainingSeconds / TurnSeconds, 0, 1);
            _fraction.Set(fraction, VisualRoot is not null, isRefill: fraction > _fraction.Value);
            InvalidateVisual();
        }
    }

    public override void Render(DrawingContext context)
    {
        var radius = Math.Min(Bounds.Width, Bounds.Height) / 2;
        if (radius <= 0 || InkBrush is not { } ink)
            return;
        var center = new Rect(Bounds.Size).Center;

        context.DrawEllipse(FaceBrush, null, center, radius, radius);

        var wedgeRadius = radius * (Compact ? 0.74 : 0.66);
        using (context.PushOpacity(0.16))
            context.DrawEllipse(null, new Pen(ink), center, wedgeRadius, wedgeRadius);
        DrawWedge(context, center, wedgeRadius);
        var graduation = CurrentGraduation;
        DrawGraduations(context, ink, center, radius, graduation);
        if (!Compact)
        {
            DrawNumerals(context, ink, center, radius * 0.79, graduation);
            DrawUnit(context, ink, center, radius * 0.4);
        }
        DrawNeedle(context, center, radius, wedgeRadius);
    }

    private void DrawWedge(DrawingContext context, Point center, double radius)
    {
        var fraction = _fraction.Value;
        if (fraction <= 0 || WedgeBrush is not { } brush)
            return;

        using var _ = context.PushOpacity(IsPaused ? 0.45 : 1);
        if (fraction >= 1)
        {
            context.DrawEllipse(brush, null, center, radius, radius);
            return;
        }

        var sweep = fraction * 2 * Math.PI;
        var geometry = new StreamGeometry();
        using (var g = geometry.Open())
        {
            g.BeginFigure(center, isFilled: true);
            g.LineTo(PointAt(center, radius, 0));
            g.ArcTo(PointAt(center, radius, sweep), new Size(radius, radius), 0, isLargeArc: sweep > Math.PI, SweepDirection.Clockwise);
            g.EndFigure(isClosed: true);
        }
        context.DrawGeometry(brush, null, geometry);
    }

    private void DrawGraduations(DrawingContext context, IBrush ink, Point center, double radius, Graduation graduation)
    {
        var major = new Pen(ink, Compact ? 1.2 : 2);
        var minor = new Pen(ink, 1);
        var ticksPerStep = Compact ? 1 : graduation.TicksPerStep;
        var interval = (double)graduation.Step / ticksPerStep;

        // The last tick must stay clear of the 12 o'clock mark when the phase isn't a whole number of ticks.
        for (var i = 0; i == 0 || TurnSeconds - i * interval > interval * 0.3; i++)
        {
            // A major tick only belongs where a numeral is printed (see DrawNumerals).
            var isMajor = i % ticksPerStep == 0
                          && (i == 0 || TurnSeconds - i * interval >= graduation.Step * MinFinalGap);
            var angle = i * interval / TurnSeconds * 2 * Math.PI;
            var inner = radius * (isMajor ? 0.88 : 0.92);
            using (context.PushOpacity(isMajor ? 1 : 0.45))
                context.DrawLine(isMajor ? major : minor, PointAt(center, inner, angle), PointAt(center, radius * 0.96, angle));
        }
    }

    private void DrawNumerals(DrawingContext context, IBrush ink, Point center, double radius, Graduation graduation)
    {
        var typeface = new Typeface(FontFamily, FontStyle.Normal, FontWeight.Bold);
        var unit = CountsSeconds ? 1 : 60;
        for (var i = 0; i == 0 || TurnSeconds - i * graduation.Step >= graduation.Step * MinFinalGap; i++)
        {
            var value = i * graduation.Step;
            var label = (value / unit).ToString(CultureInfo.InvariantCulture);
            var text = new FormattedText(label, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, NumeralSize, ink);
            var p = PointAt(center, radius, value / TurnSeconds * 2 * Math.PI);
            context.DrawText(text, new Point(p.X - text.Width / 2, p.Y - text.Height / 2));
        }
    }

    /// <summary>Prints what the numerals count, since the same digits can mean seconds or minutes.</summary>
    private void DrawUnit(DrawingContext context, IBrush ink, Point center, double offset)
    {
        var typeface = new Typeface(FontFamily, FontStyle.Normal, FontWeight.Bold);
        var text = new FormattedText(CountsSeconds ? "SEC" : "MIN", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, 9, ink);
        context.DrawText(text, new Point(center.X - text.Width / 2, center.Y + offset - text.Height / 2));
    }

    /// <summary>A slim pointer along the wedge's edge, stopping short of the numerals, over a machined hub.</summary>
    private void DrawNeedle(DrawingContext context, Point center, double radius, double length)
    {
        if (NeedleBrush is not { } needle)
            return;
        var angle = _fraction.Value * 2 * Math.PI;
        context.DrawLine(new Pen(needle, Compact ? 1.5 : 2.5, lineCap: PenLineCap.Round),
            PointAt(center, radius * -0.1, angle), PointAt(center, length, angle));

        var hub = radius * (Compact ? 0.12 : 0.13);
        context.DrawEllipse(needle, null, center, hub, hub);
        if (FaceBrush is { } face)
            context.DrawEllipse(face, null, center, hub * 0.32, hub * 0.32);
    }

    /// <summary>Point on a circle, <paramref name="angle"/> radians clockwise from 12 o'clock.</summary>
    private static Point PointAt(Point center, double radius, double angle) =>
        new(center.X + radius * Math.Sin(angle), center.Y - radius * Math.Cos(angle));
}
