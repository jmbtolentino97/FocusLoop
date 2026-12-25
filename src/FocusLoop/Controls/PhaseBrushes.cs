using Avalonia;
using Avalonia.Media;

namespace FocusLoop.Controls;

/// <summary>
/// Inherited attached brushes carrying the current phase's accent colours down the visual tree.
/// A window sets them once (via styles keyed on its phase class); any descendant can bind to them.
/// </summary>
public sealed class PhaseBrushes : AvaloniaObject
{
    public static readonly AttachedProperty<IBrush?> AccentProperty =
        AvaloniaProperty.RegisterAttached<PhaseBrushes, AvaloniaObject, IBrush?>("Accent", inherits: true);

    public static readonly AttachedProperty<IBrush?> AccentSoftProperty =
        AvaloniaProperty.RegisterAttached<PhaseBrushes, AvaloniaObject, IBrush?>("AccentSoft", inherits: true);

    /// <summary>Tinted accent for progress-ring tracks.</summary>
    public static readonly AttachedProperty<IBrush?> TrackProperty =
        AvaloniaProperty.RegisterAttached<PhaseBrushes, AvaloniaObject, IBrush?>("Track", inherits: true);

    public static IBrush? GetAccent(AvaloniaObject element) => element.GetValue(AccentProperty);
    public static void SetAccent(AvaloniaObject element, IBrush? value) => element.SetValue(AccentProperty, value);

    public static IBrush? GetAccentSoft(AvaloniaObject element) => element.GetValue(AccentSoftProperty);
    public static void SetAccentSoft(AvaloniaObject element, IBrush? value) => element.SetValue(AccentSoftProperty, value);

    public static IBrush? GetTrack(AvaloniaObject element) => element.GetValue(TrackProperty);
    public static void SetTrack(AvaloniaObject element, IBrush? value) => element.SetValue(TrackProperty, value);
}
