namespace FocusLoop.Core;

/// <summary>
/// What a duration's + and - buttons do. Steps suit the size of the value: 5 seconds under a minute, 1 minute under an
/// hour, 5 minutes above that. Off-grid values land on the grid first, so 25:30 goes to 26:00 or 25:00.
/// </summary>
public static class DurationStep
{
    public static TimeSpan Up(TimeSpan value)
    {
        var seconds = (long)value.TotalSeconds;
        var step = StepFor(seconds, goingUp: true);
        return Clamp((seconds / step + 1) * step);
    }

    public static TimeSpan Down(TimeSpan value)
    {
        var seconds = (long)value.TotalSeconds;
        var step = StepFor(seconds, goingUp: false);
        return Clamp(((seconds + step - 1) / step - 1) * step);
    }

    private static long StepFor(long seconds, bool goingUp)
    {
        // Going down from exactly a minute or an hour uses the finer step of the range being entered.
        var reference = goingUp ? seconds : seconds - 1;
        return reference < 60 ? 5 : reference < 3600 ? 60 : 300;
    }

    private static TimeSpan Clamp(long seconds) =>
        TimeSpan.FromSeconds(Math.Clamp(seconds, (long)TimerSettings.MinDuration.TotalSeconds, (long)TimerSettings.MaxDuration.TotalSeconds));
}
