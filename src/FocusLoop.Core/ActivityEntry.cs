namespace FocusLoop.Core;

public enum ActivityOutcome
{
    /// <summary>Ran to its end.</summary>
    Completed,

    /// <summary>The user skipped the rest of it.</summary>
    Skipped,

    /// <summary>Reset, or the app closed, part way through.</summary>
    Interrupted,
}

/// <summary>One stretch of focus or break time. <paramref name="Active"/> is the time actually spent, without pauses.</summary>
public sealed record ActivityEntry(Phase Phase, DateTimeOffset StartedAt, DateTimeOffset EndedAt, TimeSpan Active, ActivityOutcome Outcome)
{
    /// <summary>The calendar day it counts towards, as it was where the user was at the time.</summary>
    public DateOnly Day => DateOnly.FromDateTime(EndedAt.DateTime);
}
