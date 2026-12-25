using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace FocusLoop.Controls;

/// <summary>Circular progress: a full track with a round-capped arc drawn clockwise from 12 o'clock.</summary>
public sealed class ProgressArc : Control
{
    public static readonly StyledProperty<double> ProgressProperty =
        AvaloniaProperty.Register<ProgressArc, double>(nameof(Progress));

    public static readonly StyledProperty<double> ThicknessProperty =
        AvaloniaProperty.Register<ProgressArc, double>(nameof(Thickness), 10.0);

    public static readonly StyledProperty<IBrush?> TrackBrushProperty =
        AvaloniaProperty.Register<ProgressArc, IBrush?>(nameof(TrackBrush), Brushes.LightGray);

    public static readonly StyledProperty<IBrush?> ArcBrushProperty =
        AvaloniaProperty.Register<ProgressArc, IBrush?>(nameof(ArcBrush), Brushes.DodgerBlue);

    static ProgressArc()
    {
        AffectsRender<ProgressArc>(ProgressProperty, ThicknessProperty, TrackBrushProperty, ArcBrushProperty);
    }

    /// <summary>Fraction complete, clamped to [0, 1].</summary>
    public double Progress { get => GetValue(ProgressProperty); set => SetValue(ProgressProperty, value); }
    public double Thickness { get => GetValue(ThicknessProperty); set => SetValue(ThicknessProperty, value); }
    public IBrush? TrackBrush { get => GetValue(TrackBrushProperty); set => SetValue(TrackBrushProperty, value); }
    public IBrush? ArcBrush { get => GetValue(ArcBrushProperty); set => SetValue(ArcBrushProperty, value); }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        var thickness = Math.Max(0, Thickness);
        var radius = (Math.Min(Bounds.Width, Bounds.Height) - thickness) / 2.0;
        if (radius <= 0 || thickness <= 0)
            return;

        var center = new Rect(Bounds.Size).Center;

        if (TrackBrush is { } track)
            context.DrawEllipse(null, new Pen(track, thickness), center, radius, radius);

        var progress = double.IsNaN(Progress) ? 0 : Math.Clamp(Progress, 0, 1);
        if (progress <= 0 || ArcBrush is not { } arcBrush)
            return;

        var pen = new Pen(arcBrush, thickness, lineCap: PenLineCap.Round);
        if (progress >= 1)
        {
            context.DrawEllipse(null, pen, center, radius, radius);
            return;
        }

        var sweep = progress * 2 * Math.PI;
        var start = PointAt(center, radius, 0);
        var end = PointAt(center, radius, sweep);
        var geometry = new StreamGeometry();
        using (var g = geometry.Open())
        {
            g.BeginFigure(start, isFilled: false);
            g.ArcTo(end, new Size(radius, radius), 0, isLargeArc: sweep > Math.PI, SweepDirection.Clockwise);
            g.EndFigure(isClosed: false);
        }
        context.DrawGeometry(null, pen, geometry);
    }

    /// <summary>Point on the circle, <paramref name="angle"/> radians clockwise from 12 o'clock.</summary>
    private static Point PointAt(Point center, double radius, double angle) =>
        new(center.X + radius * Math.Sin(angle), center.Y - radius * Math.Cos(angle));
}
