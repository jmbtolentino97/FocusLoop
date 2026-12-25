namespace FocusLoop.Core;

/// <summary>
/// Immutable, always-valid timer configuration. Out-of-range values are rejected at construction,
/// so consumers never need to re-validate. Use the <c>IsValid*</c> helpers to check user input first.
/// </summary>
public sealed record TimerSettings
{
    public static readonly TimeSpan MinDuration = TimeSpan.FromSeconds(1);
    public static readonly TimeSpan MaxDuration = TimeSpan.FromHours(24);
    public const int MinSessionsBeforeLongBreak = 1;
    public const int MaxSessionsBeforeLongBreak = 99;

    public TimeSpan WorkDuration { get; init => field = RequireValidDuration(value); } = TimeSpan.FromMinutes(25);
    public TimeSpan ShortBreakDuration { get; init => field = RequireValidDuration(value); } = TimeSpan.FromMinutes(5);
    public TimeSpan LongBreakDuration { get; init => field = RequireValidDuration(value); } = TimeSpan.FromMinutes(15);

    /// <summary>Number of completed work sessions after which a long break (instead of a short one) follows.</summary>
    public int SessionsBeforeLongBreak { get; init => field = RequireValidSessionCount(value); } = 4;

    public bool AutoStartWork { get; init; }
    public bool AutoStartBreak { get; init; }

    public TimeSpan DurationOf(Phase phase) => phase switch
    {
        Phase.Work => WorkDuration,
        Phase.ShortBreak => ShortBreakDuration,
        Phase.LongBreak => LongBreakDuration,
        _ => throw new ArgumentOutOfRangeException(nameof(phase), phase, null),
    };

    public bool AutoStarts(Phase phase) => phase.IsBreak() ? AutoStartBreak : AutoStartWork;

    public static bool IsValidDuration(TimeSpan duration) => duration >= MinDuration && duration <= MaxDuration;

    public static bool IsValidSessionCount(int count) =>
        count is >= MinSessionsBeforeLongBreak and <= MaxSessionsBeforeLongBreak;

    private static TimeSpan RequireValidDuration(TimeSpan value) =>
        IsValidDuration(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, $"Duration must be between {MinDuration} and {MaxDuration}.");

    private static int RequireValidSessionCount(int value) =>
        IsValidSessionCount(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value,
                $"Session count must be between {MinSessionsBeforeLongBreak} and {MaxSessionsBeforeLongBreak}.");
}
