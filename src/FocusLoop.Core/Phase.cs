namespace FocusLoop.Core;

public enum Phase
{
    Work,
    ShortBreak,
    LongBreak,
}

public static class PhaseExtensions
{
    public static bool IsBreak(this Phase phase) => phase != Phase.Work;

    public static string DisplayName(this Phase phase) => phase switch
    {
        Phase.Work => "Focus",
        Phase.ShortBreak => "Short break",
        Phase.LongBreak => "Long break",
        _ => throw new ArgumentOutOfRangeException(nameof(phase), phase, null),
    };
}
