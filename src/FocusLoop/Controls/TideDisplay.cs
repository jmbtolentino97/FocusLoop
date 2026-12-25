using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace FocusLoop.Controls;

/// <summary>
/// A two-colour poster. A field of colour fills the control and drains from the top as time passes; the type is
/// printed over it and swaps colour exactly at the waterline. Stacked, it prints the time as huge rows (minutes over
/// seconds) beside the rotated <see cref="Label"/>, or as one huge line beside it when the stage is landscape, as on a
/// full screen. Otherwise it prints the time on one centred line.
/// </summary>
public sealed class TideDisplay : Control
{
    private const double ReferenceSize = 100;
    private const string Digits = "0123456789";

    public static readonly StyledProperty<string?> TextProperty =
        AvaloniaProperty.Register<TideDisplay, string?>(nameof(Text));

    public static readonly StyledProperty<string?> LabelProperty =
        AvaloniaProperty.Register<TideDisplay, string?>(nameof(Label));

    public static readonly StyledProperty<string?> CaptionProperty =
        AvaloniaProperty.Register<TideDisplay, string?>(nameof(Caption));

    public static readonly StyledProperty<double> ProgressProperty =
        AvaloniaProperty.Register<TideDisplay, double>(nameof(Progress));

    public static readonly StyledProperty<bool> StackedProperty =
        AvaloniaProperty.Register<TideDisplay, bool>(nameof(Stacked));

    public static readonly StyledProperty<bool> IsPausedProperty =
        AvaloniaProperty.Register<TideDisplay, bool>(nameof(IsPaused));

    public static readonly StyledProperty<double> StagePaddingProperty =
        AvaloniaProperty.Register<TideDisplay, double>(nameof(StagePadding), 20);

    public static readonly StyledProperty<IBrush?> PageBrushProperty =
        AvaloniaProperty.Register<TideDisplay, IBrush?>(nameof(PageBrush));

    public static readonly StyledProperty<IBrush?> TideBrushProperty =
        AvaloniaProperty.Register<TideDisplay, IBrush?>(nameof(TideBrush));

    public static readonly StyledProperty<IBrush?> InkOnPageProperty =
        AvaloniaProperty.Register<TideDisplay, IBrush?>(nameof(InkOnPage));

    public static readonly StyledProperty<IBrush?> InkOnTideProperty =
        AvaloniaProperty.Register<TideDisplay, IBrush?>(nameof(InkOnTide));

    public static readonly StyledProperty<double> FieldOpacityProperty =
        AvaloniaProperty.Register<TideDisplay, double>(nameof(FieldOpacity), 1.0);

    public static readonly StyledProperty<FontFamily> FontFamilyProperty =
        TextElement.FontFamilyProperty.AddOwner<TideDisplay>();

    private readonly Dictionary<string, Geometry> _glyphs = [];
    private readonly EasedValue _level;

    static TideDisplay()
    {
        AffectsRender<TideDisplay>(TextProperty, LabelProperty, CaptionProperty, StackedProperty, IsPausedProperty,
            StagePaddingProperty, PageBrushProperty, TideBrushProperty, InkOnPageProperty, InkOnTideProperty, FieldOpacityProperty, FontFamilyProperty);
    }

    public TideDisplay()
    {
        _level = new EasedValue(InvalidateVisual);
    }

    /// <summary>The time, with rows separated by colons (25:00 or 1:30:00).</summary>
    public string? Text { get => GetValue(TextProperty); set => SetValue(TextProperty, value); }

    /// <summary>Word printed rotated beside the stacked time.</summary>
    public string? Label { get => GetValue(LabelProperty); set => SetValue(LabelProperty, value); }

    /// <summary>Small line in the stacked layout's top-right corner.</summary>
    public string? Caption { get => GetValue(CaptionProperty); set => SetValue(CaptionProperty, value); }

    /// <summary>Fraction elapsed: 0 is a full field of colour, 1 has drained completely.</summary>
    public double Progress { get => GetValue(ProgressProperty); set => SetValue(ProgressProperty, value); }

    public bool Stacked { get => GetValue(StackedProperty); set => SetValue(StackedProperty, value); }
    public bool IsPaused { get => GetValue(IsPausedProperty); set => SetValue(IsPausedProperty, value); }
    public double StagePadding { get => GetValue(StagePaddingProperty); set => SetValue(StagePaddingProperty, value); }
    public IBrush? PageBrush { get => GetValue(PageBrushProperty); set => SetValue(PageBrushProperty, value); }
    public IBrush? TideBrush { get => GetValue(TideBrushProperty); set => SetValue(TideBrushProperty, value); }
    public IBrush? InkOnPage { get => GetValue(InkOnPageProperty); set => SetValue(InkOnPageProperty, value); }
    public IBrush? InkOnTide { get => GetValue(InkOnTideProperty); set => SetValue(InkOnTideProperty, value); }

    /// <summary>Opacity of the colour field behind the type. The type itself is always printed at full strength.</summary>
    public double FieldOpacity { get => GetValue(FieldOpacityProperty); set => SetValue(FieldOpacityProperty, value); }

    public FontFamily FontFamily { get => GetValue(FontFamilyProperty); set => SetValue(FontFamilyProperty, value); }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ProgressProperty)
        {
            var progress = double.IsNaN(Progress) ? 0 : Math.Clamp(Progress, 0, 1);
            _level.Set(progress, VisualRoot is not null, isRefill: progress < _level.Value);
            InvalidateVisual();
        }
        else if (change.Property == FontFamilyProperty)
        {
            _glyphs.Clear();
        }
    }

    public override void Render(DrawingContext context)
    {
        var bounds = new Rect(Bounds.Size);
        var waterline = bounds.Height * _level.Value;
        var above = new Rect(0, 0, bounds.Width, waterline);
        var below = new Rect(0, waterline, bounds.Width, bounds.Height - waterline);

        using (context.PushOpacity(FieldOpacity))
        {
            context.FillRectangle(PageBrush ?? Brushes.Transparent, above);
            context.FillRectangle(TideBrush ?? Brushes.Transparent, below);
            if (IsPaused)
                DrawPauseHatch(context, below);
        }

        using (context.PushClip(bounds))
        {
            using (context.PushClip(above))
                DrawType(context, InkOnPage);
            using (context.PushClip(below))
                DrawType(context, InkOnTide);
        }
    }

    private void DrawPauseHatch(DrawingContext context, Rect area)
    {
        if (area.Height <= 0 || PageBrush is not { } page)
            return;
        const double Spacing = 22;
        var pen = new Pen(page, 7);
        using (context.PushClip(area))
        using (context.PushOpacity(0.22))
        {
            for (var x = -Bounds.Height; x < Bounds.Width; x += Spacing)
                context.DrawLine(pen, new Point(x, Bounds.Height), new Point(x + Bounds.Height, 0));
        }
    }

    private void DrawType(DrawingContext context, IBrush? ink)
    {
        if (ink is null || string.IsNullOrEmpty(Text))
            return;
        if (Stacked)
            DrawStacked(context, ink);
        else
            DrawLine(context, ink, new Rect(Bounds.Size).Deflate(StagePadding));
    }

    private void DrawStacked(DrawingContext context, IBrush ink)
    {
        var padding = StagePadding;
        var area = new Rect(Bounds.Size).Deflate(padding);
        if (area.Width <= 0 || area.Height <= 0)
            return;

        var gap = padding * 0.55;
        if (area.Width > area.Height)
        {
            DrawLandscape(context, ink, area, gap);
            return;
        }

        var rows = Text!.Split(':');
        var cell = DigitCell();
        var columns = rows.Max(r => r.Length);

        // Digits take the height they can, but always leave a column for the rotated label.
        var scale = Math.Min(
            (area.Height - gap * (rows.Length - 1)) / (rows.Length * cell.Height),
            area.Width * 0.68 / (columns * cell.Width));

        var y = area.Top;
        foreach (var row in rows)
        {
            var x = area.Left;
            foreach (var c in row)
            {
                DrawGlyph(context, ink, c, new Rect(x, y, cell.Width * scale, cell.Height * scale), scale);
                x += cell.Width * scale;
            }
            y += cell.Height * scale + gap;
        }

        var digitsRight = area.Left + columns * cell.Width * scale;
        var column = new Rect(digitsRight + gap, area.Top, Math.Max(0, area.Right - digitsRight - gap), area.Height);
        DrawLabelColumn(context, ink, column);
    }

    private void DrawLandscape(DrawingContext context, IBrush ink, Rect area, double gap)
    {
        var column = area.Width * 0.18;
        DrawLine(context, ink, new Rect(area.X, area.Y, area.Width - column - gap, area.Height));
        DrawLabelColumn(context, ink, new Rect(area.Right - column, area.Y, column, area.Height));
    }

    private void DrawLabelColumn(DrawingContext context, IBrush ink, Rect column)
    {
        var captionHeight = string.IsNullOrEmpty(Caption) ? 0 : DrawCaption(context, ink, column);
        DrawRotatedLabel(context, ink, column.Deflate(new Thickness(0, captionHeight, 0, 0)));
    }

    private double DrawCaption(DrawingContext context, IBrush ink, Rect column)
    {
        var geometry = Glyph(Caption!);
        var scale = Math.Min(0.17, column.Width / Math.Max(1, geometry.Bounds.Width));
        using (context.PushTransform(
                   Matrix.CreateTranslation(-geometry.Bounds.Right, -geometry.Bounds.Top)
                   * Matrix.CreateScale(scale, scale)
                   * Matrix.CreateTranslation(column.Right, column.Top)))
        {
            context.DrawGeometry(ink, null, geometry);
        }
        return geometry.Bounds.Height * scale + 14;
    }

    /// <summary>Reads bottom-to-top, flush with the bottom-right corner.</summary>
    private void DrawRotatedLabel(DrawingContext context, IBrush ink, Rect column)
    {
        if (string.IsNullOrEmpty(Label) || column.Width <= 0 || column.Height <= 0)
            return;
        var geometry = Glyph(Label);
        var word = geometry.Bounds;
        var scale = Math.Min(column.Height / word.Width, column.Width / word.Height);
        using (context.PushTransform(
                   Matrix.CreateTranslation(-word.Left, -word.Top)
                   * Matrix.CreateScale(scale, scale)
                   * Matrix.CreateRotation(-Math.PI / 2)
                   * Matrix.CreateTranslation(column.Right - word.Height * scale, column.Bottom)))
        {
            context.DrawGeometry(ink, null, geometry);
        }
    }

    private void DrawLine(DrawingContext context, IBrush ink, Rect area)
    {
        var text = Text!;
        var cell = DigitCell();
        var width = text.Sum(c => LineCellWidth(c, cell));
        var scale = Math.Min(area.Height / cell.Height, area.Width / width);
        var x = area.Center.X - width * scale / 2;
        var y = area.Center.Y - cell.Height * scale / 2;
        foreach (var c in text)
        {
            var w = LineCellWidth(c, cell) * scale;
            DrawGlyph(context, ink, c, new Rect(x, y, w, cell.Height * scale), scale);
            x += w;
        }
    }

    /// <summary>Digits share one width, so they don't shift as they change. Anything else takes only the room it needs.</summary>
    private double LineCellWidth(char c, Size cell) => c switch
    {
        >= '0' and <= '9' => cell.Width,
        ' ' => cell.Width * 0.4,
        _ => Glyph(c.ToString()).Bounds.Width + cell.Width * 0.18,
    };

    /// <summary>Prints one character centred in its cell, so the digits don't shift as they change.</summary>
    private void DrawGlyph(DrawingContext context, IBrush ink, char c, Rect cell, double scale)
    {
        var geometry = Glyph(c.ToString());
        var digitTop = Digits.Min(d => Glyph(d.ToString()).Bounds.Top);
        var x = cell.X + (cell.Width - geometry.Bounds.Width * scale) / 2 - geometry.Bounds.Left * scale;
        var y = cell.Y - digitTop * scale;
        using (context.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(x, y)))
            context.DrawGeometry(ink, null, geometry);
    }

    /// <summary>The box every digit fits in at the reference size, with a little tracking.</summary>
    private Size DigitCell()
    {
        var width = Digits.Max(d => Glyph(d.ToString()).Bounds.Width);
        var top = Digits.Min(d => Glyph(d.ToString()).Bounds.Top);
        var bottom = Digits.Max(d => Glyph(d.ToString()).Bounds.Bottom);
        return new Size(width * 1.08, bottom - top);
    }

    /// <summary>Vector outline of some text at the reference size. Outlines scale and clip without re-shaping text.</summary>
    private Geometry Glyph(string text)
    {
        if (_glyphs.TryGetValue(text, out var geometry))
            return geometry;
        var formatted = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(FontFamily), ReferenceSize, Brushes.Black);
        geometry = formatted.BuildGeometry(default) ?? new StreamGeometry();
        _glyphs[text] = geometry;
        return geometry;
    }
}
