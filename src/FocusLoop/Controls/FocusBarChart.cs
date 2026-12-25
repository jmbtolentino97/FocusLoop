using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Media;
using FocusLoop.Core;

namespace FocusLoop.Controls;

/// <summary>
/// Focus time per day as columns: thin bars rounded at the top and square on the baseline, hairline gridlines, and the exact
/// figures on hover. One series, so no legend; the heading beside the chart names it.
/// </summary>
public sealed class FocusBarChart : Control
{
    private const double AxisWidth = 34;
    private const double LabelHeight = 22;
    private const double TopPadding = 10;
    private const double MaxBarWidth = 24;
    private const double BarGap = 2;
    private const double BarRadius = 4;
    private const double MinBarHeight = 2; // So that a little focus still shows.
    private const double LabelSize = 11;

    public static readonly StyledProperty<IReadOnlyList<DayTotal>?> DaysProperty =
        AvaloniaProperty.Register<FocusBarChart, IReadOnlyList<DayTotal>?>(nameof(Days));

    public static readonly StyledProperty<IBrush?> BarBrushProperty =
        AvaloniaProperty.Register<FocusBarChart, IBrush?>(nameof(BarBrush));

    public static readonly StyledProperty<IBrush?> GridBrushProperty =
        AvaloniaProperty.Register<FocusBarChart, IBrush?>(nameof(GridBrush));

    public static readonly StyledProperty<IBrush?> LabelBrushProperty =
        AvaloniaProperty.Register<FocusBarChart, IBrush?>(nameof(LabelBrush));

    public static readonly StyledProperty<IBrush?> TextBrushProperty =
        AvaloniaProperty.Register<FocusBarChart, IBrush?>(nameof(TextBrush));

    public static readonly StyledProperty<IBrush?> HoverBrushProperty =
        AvaloniaProperty.Register<FocusBarChart, IBrush?>(nameof(HoverBrush));

    public static readonly StyledProperty<IBrush?> ReadoutBrushProperty =
        AvaloniaProperty.Register<FocusBarChart, IBrush?>(nameof(ReadoutBrush));

    public static readonly StyledProperty<FontFamily> FontFamilyProperty =
        TextElement.FontFamilyProperty.AddOwner<FocusBarChart>();

    private int? _hovered;

    static FocusBarChart()
    {
        AffectsRender<FocusBarChart>(DaysProperty, BarBrushProperty, GridBrushProperty, LabelBrushProperty,
            TextBrushProperty, HoverBrushProperty, ReadoutBrushProperty, FontFamilyProperty);
    }

    public IReadOnlyList<DayTotal>? Days { get => GetValue(DaysProperty); set => SetValue(DaysProperty, value); }
    public IBrush? BarBrush { get => GetValue(BarBrushProperty); set => SetValue(BarBrushProperty, value); }
    public IBrush? GridBrush { get => GetValue(GridBrushProperty); set => SetValue(GridBrushProperty, value); }
    public IBrush? LabelBrush { get => GetValue(LabelBrushProperty); set => SetValue(LabelBrushProperty, value); }
    public IBrush? TextBrush { get => GetValue(TextBrushProperty); set => SetValue(TextBrushProperty, value); }
    public IBrush? HoverBrush { get => GetValue(HoverBrushProperty); set => SetValue(HoverBrushProperty, value); }
    public IBrush? ReadoutBrush { get => GetValue(ReadoutBrushProperty); set => SetValue(ReadoutBrushProperty, value); }
    public FontFamily FontFamily { get => GetValue(FontFamilyProperty); set => SetValue(FontFamilyProperty, value); }

    private Rect Plot => new(AxisWidth, TopPadding,
        Math.Max(0, Bounds.Width - AxisWidth), Math.Max(0, Bounds.Height - TopPadding - LabelHeight));

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        SetHovered(ColumnAt(e.GetPosition(this)));
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        SetHovered(null);
    }

    private void SetHovered(int? column)
    {
        if (column == _hovered)
            return;
        _hovered = column;
        InvalidateVisual();
    }

    /// <summary>The whole height of a column is its target, so that short and empty days can be hovered too.</summary>
    private int? ColumnAt(Point point)
    {
        if (Days is not { Count: > 0 } days || Plot.Width <= 0 || point.X < Plot.Left || point.X >= Plot.Right)
            return null;
        return Math.Clamp((int)((point.X - Plot.Left) / (Plot.Width / days.Count)), 0, days.Count - 1);
    }

    public override void Render(DrawingContext context)
    {
        // A transparent fill, so that the empty space between bars still receives the pointer.
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));

        if (Days is not { Count: > 0 } days || Plot.Height <= 0 || Plot.Width <= 0)
            return;

        var largest = days.Max(d => d.Focus);
        var step = ActivityStats.AxisStepMinutes(largest);
        var divisions = Math.Max(1, (int)Math.Ceiling(largest.TotalMinutes / step));
        var top = (double)step * divisions;

        DrawGrid(context, step, divisions);

        var slot = Plot.Width / days.Count;
        var barWidth = Math.Clamp(slot - BarGap, 1, MaxBarWidth);
        for (var i = 0; i < days.Count; i++)
        {
            var center = Plot.Left + slot * (i + 0.5);
            if (i == _hovered && HoverBrush is { } hover)
                context.FillRectangle(hover, new Rect(Plot.Left + slot * i, Plot.Top, slot, Plot.Height));

            var minutes = days[i].Focus.TotalMinutes;
            if (minutes > 0 && BarBrush is { } bar)
            {
                var height = Math.Max(MinBarHeight, Plot.Height * minutes / top);
                context.DrawGeometry(bar, null, Column(new Rect(center - barWidth / 2, Plot.Bottom - height, barWidth, height)));
            }
        }

        DrawDayLabels(context, days, slot);
        if (_hovered is { } index && index < days.Count)
            DrawReadout(context, days[index], Plot.Left + slot * index, slot);
    }

    private void DrawGrid(DrawingContext context, int step, int divisions)
    {
        var pen = GridBrush is { } grid ? new Pen(grid) : null;
        for (var i = 0; i <= divisions; i++)
        {
            var y = Math.Round(Plot.Bottom - Plot.Height * i / divisions) + 0.5;
            if (pen is not null)
                context.DrawLine(pen, new Point(Plot.Left, y), new Point(Plot.Right, y));

            var label = Text(AxisLabel(step * i), LabelBrush);
            context.DrawText(label, new Point(AxisWidth - label.Width - 8, y - label.Height / 2));
        }
    }

    private void DrawDayLabels(DrawingContext context, IReadOnlyList<DayTotal> days, double slot)
    {
        var y = Plot.Bottom + 6;
        if (days.Count <= 7)
        {
            for (var i = 0; i < days.Count; i++)
            {
                var label = Text(days[i].Day.ToString("ddd", CultureInfo.CurrentCulture), LabelBrush);
                context.DrawText(label, new Point(Plot.Left + slot * (i + 0.5) - label.Width / 2, y));
            }
            return;
        }

        // Weekly, counted back from today, so that the most recent day is always labelled.
        for (var i = days.Count - 1; i >= 0; i -= 7)
        {
            var label = Text(days[i].Day.ToString("MMM d", CultureInfo.CurrentCulture), LabelBrush);
            var x = Math.Clamp(Plot.Left + slot * (i + 0.5) - label.Width / 2, Plot.Left, Bounds.Width - label.Width);
            context.DrawText(label, new Point(x, y));
        }
    }

    /// <summary>Beside its column rather than over it, so that it never hides the bar it describes.</summary>
    private void DrawReadout(DrawingContext context, DayTotal day, double columnLeft, double slot)
    {
        var value = Text(StatisticsFormat.Time(day.Focus), TextBrush, FontWeight.SemiBold, 13);
        var detail = Text($"{day.Day.ToString("ddd, MMM d", CultureInfo.CurrentCulture)} · {StatisticsFormat.Sessions(day.Sessions)}", LabelBrush);

        const double Padding = 8;
        var size = new Size(Math.Max(value.Width, detail.Width) + Padding * 2, value.Height + detail.Height + Padding * 2);
        const double Gap = 4;
        var right = columnLeft + slot + Gap;
        var x = right + size.Width <= Plot.Right ? right : Math.Max(Plot.Left, columnLeft - size.Width - Gap);
        var box = new Rect(x, TopPadding, size.Width, size.Height);

        context.DrawRectangle(ReadoutBrush, GridBrush is { } grid ? new Pen(grid) : null, box, 4, 4);
        context.DrawText(value, new Point(box.X + Padding, box.Y + Padding));
        context.DrawText(detail, new Point(box.X + Padding, box.Y + Padding + value.Height));
    }

    private FormattedText Text(string text, IBrush? brush, FontWeight weight = FontWeight.Normal, double size = LabelSize) =>
        new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(FontFamily, FontStyle.Normal, weight), size, brush ?? Brushes.Gray);

    private static string AxisLabel(int minutes) => minutes switch
    {
        0 => "0",
        >= 60 when minutes % 60 == 0 => string.Create(CultureInfo.CurrentCulture, $"{minutes / 60}h"),
        _ => string.Create(CultureInfo.CurrentCulture, $"{minutes}m"),
    };

    /// <summary>Rounded at the data end, square where it meets the baseline.</summary>
    private static StreamGeometry Column(Rect r)
    {
        var radius = Math.Min(BarRadius, Math.Min(r.Width / 2, r.Height));
        var geometry = new StreamGeometry();
        using var g = geometry.Open();
        g.BeginFigure(r.BottomLeft, isFilled: true);
        g.LineTo(new Point(r.Left, r.Top + radius));
        g.ArcTo(new Point(r.Left + radius, r.Top), new Size(radius, radius), 0, false, SweepDirection.Clockwise);
        g.LineTo(new Point(r.Right - radius, r.Top));
        g.ArcTo(new Point(r.Right, r.Top + radius), new Size(radius, radius), 0, false, SweepDirection.Clockwise);
        g.LineTo(r.BottomRight);
        g.EndFigure(isClosed: true);
        return geometry;
    }
}
