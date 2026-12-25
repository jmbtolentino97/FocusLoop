using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace FocusLoop.Controls;

/// <summary>A thin bar filling from the left, gliding between updates so that it never jumps.</summary>
public sealed class NoticeProgress : Control
{
    private const double TrackOpacity = 0.3;

    public static readonly StyledProperty<double> ProgressProperty =
        AvaloniaProperty.Register<NoticeProgress, double>(nameof(Progress));

    public static readonly StyledProperty<IBrush?> BarBrushProperty =
        AvaloniaProperty.Register<NoticeProgress, IBrush?>(nameof(BarBrush));

    private readonly EasedValue _value;

    static NoticeProgress()
    {
        AffectsRender<NoticeProgress>(BarBrushProperty);
    }

    public NoticeProgress()
    {
        _value = new EasedValue(InvalidateVisual);
    }

    /// <summary>Fraction filled, from 0 to 1.</summary>
    public double Progress { get => GetValue(ProgressProperty); set => SetValue(ProgressProperty, value); }
    public IBrush? BarBrush { get => GetValue(BarBrushProperty); set => SetValue(BarBrushProperty, value); }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ProgressProperty)
        {
            _value.Set(Math.Clamp(Progress, 0, 1), VisualRoot is not null, isRefill: false);
            InvalidateVisual();
        }
    }

    public override void Render(DrawingContext context)
    {
        if (BarBrush is not { } brush)
            return;
        var bounds = new Rect(Bounds.Size);
        using (context.PushOpacity(TrackOpacity))
            context.FillRectangle(brush, bounds);
        context.FillRectangle(brush, new Rect(0, 0, bounds.Width * _value.Value, bounds.Height));
    }
}
