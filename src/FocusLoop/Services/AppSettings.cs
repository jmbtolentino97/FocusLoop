using FocusLoop.Core;

namespace FocusLoop.Services;

public enum AppTheme
{
    /// <summary>Follow the operating system's light/dark setting.</summary>
    System,
    Light,
    Dark,
}

/// <summary>The app's look: layout, typography and palette. Each design comes in a light and a dark mode (<see cref="AppTheme"/>).</summary>
public enum AppDesign
{
    /// <summary>Soft cards around a progress ring.</summary>
    Classic,

    /// <summary>Two-colour poster: huge stacked numerals and a colour field that drains as time passes.</summary>
    Tide,

    /// <summary>A desk instrument: graduated dial with a shrinking wedge, readout window and hardware keys.</summary>
    Instrument,
}

public sealed record AppSettings
{
    public TimerSettings Timer { get; init; } = new();

    /// <summary>
    /// Cover the screen, always on top, while a break is running.
    /// The name predates that behaviour; it is kept so existing settings files carry over.
    /// </summary>
    public bool ShowWindowOnBreak { get; init; }

    /// <summary>Swap the main window for the mini timer whenever a focus session starts, and whenever the user leaves the main window during one.</summary>
    public bool MiniTimerDuringFocus { get; init; }

    /// <summary>How often to remind the user while the timer is paused or not started.</summary>
    public TimeSpan ReminderInterval { get; init; } = TimeSpan.FromMinutes(5);

    /// <summary>How long before the end of a focus session the "break is near" notice begins.</summary>
    public TimeSpan BreakNoticeLead { get; init; } = BreakNotice.DefaultLead;

    /// <summary>How much time the break notice's extend button adds to the focus session.</summary>
    public TimeSpan FocusExtension { get; init; } = TimeSpan.FromMinutes(5);

    /// <summary>Look for new versions once a day. The user can always look themselves, in Settings.</summary>
    public bool CheckForUpdates { get; init; } = true;

    public AppTheme Theme { get; init; } = AppTheme.System;

    public AppDesign Design { get; init; } = AppDesign.Classic;
}
