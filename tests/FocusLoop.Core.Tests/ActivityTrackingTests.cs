using FocusLoop.Core;
using Microsoft.Extensions.Time.Testing;

namespace FocusLoop.Core.Tests;

public class ActivityTrackingTests
{
    private static readonly TimerSettings Settings = new()
    {
        WorkDuration = TimeSpan.FromMinutes(10),
        ShortBreakDuration = TimeSpan.FromMinutes(2),
        LongBreakDuration = TimeSpan.FromMinutes(5),
        SessionsBeforeLongBreak = 2,
    };

    private readonly FakeTimeProvider _clock = new();
    private readonly List<ActivityEntry> _entries = [];

    private PomodoroTimer Create(TimerSettings? settings = null)
    {
        var timer = new PomodoroTimer(settings ?? Settings, _clock);
        timer.ActivityEnded += (_, e) => _entries.Add(e);
        return timer;
    }

    private void Run(PomodoroTimer timer, TimeSpan duration)
    {
        _clock.Advance(duration);
        timer.Tick();
    }

    [Fact]
    public void Completed_focus_session_is_recorded_at_full_length()
    {
        var timer = Create();
        var started = _clock.GetLocalNow();
        timer.Start();

        Run(timer, Settings.WorkDuration);

        var entry = Assert.Single(_entries);
        Assert.Equal(Phase.Work, entry.Phase);
        Assert.Equal(ActivityOutcome.Completed, entry.Outcome);
        Assert.Equal(Settings.WorkDuration, entry.Active);
        Assert.Equal(started, entry.StartedAt);
        Assert.Equal(started + Settings.WorkDuration, entry.EndedAt);
    }

    [Fact]
    public void Time_spent_paused_is_not_counted()
    {
        var timer = Create();
        timer.Start();
        Run(timer, TimeSpan.FromMinutes(3));
        timer.Pause();
        _clock.Advance(TimeSpan.FromHours(1));
        timer.SkipFocus();

        var entry = Assert.Single(_entries);
        Assert.Equal(TimeSpan.FromMinutes(3), entry.Active);
        Assert.Equal(ActivityOutcome.Skipped, entry.Outcome);
    }

    [Fact]
    public void Skipping_a_running_focus_session_records_the_time_up_to_now()
    {
        var timer = Create();
        timer.Start();
        _clock.Advance(TimeSpan.FromMinutes(3));

        timer.SkipFocus();

        var entry = Assert.Single(_entries);
        Assert.Equal(Phase.Work, entry.Phase);
        Assert.Equal(TimeSpan.FromMinutes(3), entry.Active);
        Assert.Equal(ActivityOutcome.Skipped, entry.Outcome);
    }

    [Fact]
    public void Extended_session_is_recorded_at_its_extended_length()
    {
        var timer = Create();
        timer.Start();
        timer.ExtendFocus(TimeSpan.FromMinutes(5));

        Run(timer, TimeSpan.FromMinutes(15));

        Assert.Equal(TimeSpan.FromMinutes(15), Assert.Single(_entries).Active);
    }

    [Fact]
    public void Reset_records_the_time_as_interrupted()
    {
        var timer = Create();
        timer.Start();
        Run(timer, TimeSpan.FromMinutes(4));
        timer.Pause();

        timer.Reset();

        var entry = Assert.Single(_entries);
        Assert.Equal(ActivityOutcome.Interrupted, entry.Outcome);
        Assert.Equal(TimeSpan.FromMinutes(4), entry.Active);
    }

    [Fact]
    public void Skipped_break_is_recorded_with_the_time_taken()
    {
        var timer = Create(Settings with { AutoStartBreak = true });
        timer.Start();
        Run(timer, Settings.WorkDuration);
        Run(timer, TimeSpan.FromSeconds(30));

        timer.SkipBreak();

        Assert.Equal(2, _entries.Count);
        Assert.Equal(Phase.ShortBreak, _entries[1].Phase);
        Assert.Equal(ActivityOutcome.Skipped, _entries[1].Outcome);
        Assert.Equal(TimeSpan.FromSeconds(30), _entries[1].Active);
    }

    [Fact]
    public void A_phase_that_never_started_is_not_recorded()
    {
        var timer = Create();

        timer.Reset();
        timer.InterruptActivity();

        Assert.Empty(_entries);
    }

    [Fact]
    public void Skipping_a_waiting_break_is_not_recorded_as_a_break()
    {
        var timer = Create();
        timer.Start();
        Run(timer, Settings.WorkDuration);
        _entries.Clear();

        timer.SkipBreak();

        Assert.Empty(_entries);
    }

    [Fact]
    public void Less_than_a_second_is_not_recorded()
    {
        var timer = Create();
        timer.Start();
        Run(timer, TimeSpan.FromMilliseconds(500));
        timer.Pause();

        timer.Reset();

        Assert.Empty(_entries);
    }

    [Fact]
    public void Interrupting_a_running_session_counts_up_to_now_and_only_once()
    {
        var timer = Create();
        timer.Start();
        _clock.Advance(TimeSpan.FromMinutes(2));

        timer.InterruptActivity();
        timer.InterruptActivity();

        var entry = Assert.Single(_entries);
        Assert.Equal(TimeSpan.FromMinutes(2), entry.Active);
        Assert.Equal(ActivityOutcome.Interrupted, entry.Outcome);
    }

    [Fact]
    public void Started_time_survives_pausing()
    {
        var timer = Create();
        var started = _clock.GetLocalNow();
        timer.Start();
        Run(timer, TimeSpan.FromMinutes(1));
        timer.Pause();
        _clock.Advance(TimeSpan.FromMinutes(30));
        timer.Start();

        Run(timer, TimeSpan.FromMinutes(9));

        Assert.Equal(started, Assert.Single(_entries).StartedAt);
    }
}
