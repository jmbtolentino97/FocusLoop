using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Data;

namespace FocusLoop.Controls;

/// <summary>
/// Lightweight, compact toggle switch that mimics Avalonia's ToggleSwitch
/// but without template chrome or implicit padding. Drawn entirely in Render.
/// </summary>
public class ToggleSwitchEx : Control
{
    public static readonly StyledProperty<bool> IsCheckedProperty =
        AvaloniaProperty.Register<ToggleSwitchEx, bool>(nameof(IsChecked), defaultValue: false, defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<IBrush?> OnBrushProperty =
        AvaloniaProperty.Register<ToggleSwitchEx, IBrush?>(nameof(OnBrush), new SolidColorBrush(Color.FromUInt32(0xFF2F80ED)));

    public static readonly StyledProperty<IBrush?> OffBrushProperty =
        AvaloniaProperty.Register<ToggleSwitchEx, IBrush?>(nameof(OffBrush), new SolidColorBrush(Color.FromUInt32(0xFFE1E6EC)));

    public static readonly StyledProperty<IBrush?> KnobBrushProperty =
        AvaloniaProperty.Register<ToggleSwitchEx, IBrush?>(nameof(KnobBrush), Brushes.White);

    public static readonly StyledProperty<IBrush?> BorderBrushProperty =
        AvaloniaProperty.Register<ToggleSwitchEx, IBrush?>(nameof(BorderBrush), new SolidColorBrush(Color.FromUInt32(0x33000000)));

    public static readonly StyledProperty<double> BorderThicknessProperty =
        AvaloniaProperty.Register<ToggleSwitchEx, double>(nameof(BorderThickness), 1);

    public static readonly StyledProperty<double> KnobMarginProperty =
        AvaloniaProperty.Register<ToggleSwitchEx, double>(nameof(KnobMargin), 2);

    public bool IsChecked
    {
        get => GetValue(IsCheckedProperty);
        set => SetValue(IsCheckedProperty, value);
    }

    public IBrush? OnBrush
    {
        get => GetValue(OnBrushProperty);
        set => SetValue(OnBrushProperty, value);
    }

    public IBrush? OffBrush
    {
        get => GetValue(OffBrushProperty);
        set => SetValue(OffBrushProperty, value);
    }

    public IBrush? KnobBrush
    {
        get => GetValue(KnobBrushProperty);
        set => SetValue(KnobBrushProperty, value);
    }

    public IBrush? BorderBrush
    {
        get => GetValue(BorderBrushProperty);
        set => SetValue(BorderBrushProperty, value);
    }

    public double BorderThickness
    {
        get => GetValue(BorderThicknessProperty);
        set => SetValue(BorderThicknessProperty, value);
    }

    public double KnobMargin
    {
        get => GetValue(KnobMarginProperty);
        set => SetValue(KnobMarginProperty, value);
    }

    static ToggleSwitchEx()
    {
        AffectsRender<ToggleSwitchEx>(IsCheckedProperty,
            OnBrushProperty, OffBrushProperty, KnobBrushProperty,
            BorderBrushProperty, BorderThicknessProperty,
            KnobMarginProperty);
        AffectsMeasure<ToggleSwitchEx>(KnobMarginProperty);
        FocusableProperty.OverrideDefaultValue<ToggleSwitchEx>(true);
        CursorProperty.OverrideDefaultValue<ToggleSwitchEx>(new Cursor(StandardCursorType.Hand));
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        // Default to 40x22 like common toggle dimensions, unless constrained
        var desired = new Size(40, 22);
        if (!double.IsNaN(Width)) desired = desired.WithWidth(Width);
        if (!double.IsNaN(Height)) desired = desired.WithHeight(Height);
        var w = double.IsInfinity(availableSize.Width) ? desired.Width : Math.Min(availableSize.Width, desired.Width);
        var h = double.IsInfinity(availableSize.Height) ? desired.Height : Math.Min(availableSize.Height, desired.Height);
        return new Size(w, h);
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        var rect = new Rect(Bounds.Size);
        if (rect.Width <= 0 || rect.Height <= 0)
            return;

        var radius = rect.Height / 2.0;
        var trackBrush = IsChecked ? (OnBrush ?? Brushes.DodgerBlue) : (OffBrush ?? Brushes.LightGray);
        var pen = BorderBrush is { } bb && BorderThickness > 0 ? new Pen(bb, BorderThickness) : null;

        // Track
        context.DrawRectangle(trackBrush, pen, rect, radius, radius);

        // Knob
        var margin = Math.Max(0, KnobMargin);
        var knobSize = Math.Max(0, rect.Height - 2 * margin);
        var knobRect = new Rect(new Size(knobSize, knobSize));
        var xLeft = margin;
        var xRight = rect.Width - margin - knobSize;
        var x = IsChecked ? xRight : xLeft;
        knobRect = knobRect.WithX(x).WithY(margin);
        context.DrawRectangle(KnobBrush ?? Brushes.White, new Pen(new SolidColorBrush(Color.FromUInt32(0x33000000)), 1), knobRect, knobSize / 2, knobSize / 2);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            IsChecked = !IsChecked;
            e.Handled = true;
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key == Key.Space || e.Key == Key.Enter)
        {
            IsChecked = !IsChecked;
            e.Handled = true;
        }
    }
}

