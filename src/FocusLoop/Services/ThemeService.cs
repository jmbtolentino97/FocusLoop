using Avalonia;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;

namespace FocusLoop.Services;

public static class ThemeService
{
    private static IStyle? _designStyles;

    /// <summary>Raised after <see cref="Design"/> changes, so windows can swap their layouts.</summary>
    public static event EventHandler? DesignChanged;

    public static AppDesign Design { get; private set; } = AppDesign.Classic;

    /// <summary>Switches the whole application (all windows) to the given light/dark mode.</summary>
    public static void Apply(AppTheme theme)
    {
        if (Application.Current is not { } app)
            return;
        app.RequestedThemeVariant = theme switch
        {
            AppTheme.Light => ThemeVariant.Light,
            AppTheme.Dark => ThemeVariant.Dark,
            _ => ThemeVariant.Default, // follows the operating system
        };
    }

    /// <summary>Switches the whole application to the given design: its palette, fonts, control styles and layouts.</summary>
    public static void Apply(AppDesign design)
    {
        if (Application.Current is not { } app)
            return;

        if (_designStyles is not null)
            app.Styles.Remove(_designStyles);

        // Classic is the base styling, so it has nothing to add. Resource lookup searches Styles last-first,
        // which lets a design override any key of the base palette or of Fluent.
        _designStyles = design switch
        {
            AppDesign.Tide => Load("Tide"),
            AppDesign.Instrument => Load("Instrument"),
            _ => null,
        };
        if (_designStyles is not null)
            app.Styles.Add(_designStyles);

        SetFluentAccent(app, design);

        if (design != Design)
        {
            Design = design;
            DesignChanged?.Invoke(null, EventArgs.Empty);
        }
    }

    private static IStyle Load(string name) =>
        (IStyle)AvaloniaXamlLoader.Load(new Uri($"avares://FocusLoop/Themes/{name}.axaml"));

    /// <summary>Fluent's own controls (toggles, focused text boxes, selections) take their accent from its palette.</summary>
    private static void SetFluentAccent(Application app, AppDesign design)
    {
        if (app.Styles.OfType<FluentTheme>().FirstOrDefault() is not { } fluent)
            return;
        var (light, dark) = design switch
        {
            AppDesign.Tide => (Color.Parse("#E83A12"), Color.Parse("#FF4A1C")),
            AppDesign.Instrument => (Color.Parse("#E8590C"), Color.Parse("#FF6A1A")),
            _ => (Color.Parse("#E5533D"), Color.Parse("#FF6F59")),
        };
        fluent.Palettes[ThemeVariant.Light].Accent = light;
        fluent.Palettes[ThemeVariant.Dark].Accent = dark;
    }
}
