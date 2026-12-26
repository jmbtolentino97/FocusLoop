using FocusLoop.Core;
using Microsoft.Extensions.Time.Testing;

namespace FocusLoop.Core.Tests;

public class IdleReminderTests
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

    private readonly FakeTimeProvider _time = new();
    private readonly IdleReminder _reminder;
    private int _dueCount;

    public IdleReminderTests()
    {
        _reminder = new IdleReminder(Interval, _time);
        _reminder.Due += (_, _) => _dueCount++;
    }

    private void Advance(TimeSpan by)
    {
        _time.Advance(by);
        _reminder.Tick();
    }

    [Fact]
    public void Is_not_due_before_the_interval_has_passed()
    {
        Advance(Interval - TimeSpan.FromSeconds(1));

        Assert.Equal(0, _dueCount);
        Assert.False(_reminder.IsActive);
    }

    [Fact]
    public void Becomes_due_when_the_interval_has_passed_since_creation()
    {
        Advance(Interval);

        Assert.Equal(1, _dueCount);
        Assert.True(_reminder.IsActive);
    }

    [Fact]
    public void Repeats_every_interval_and_stays_active_in_between()
    {
        Advance(Interval);
        Advance(Interval - TimeSpan.FromSeconds(1));
        Assert.Equal(1, _dueCount);
        Assert.True(_reminder.IsActive);

        Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(2, _dueCount);
        Assert.True(_reminder.IsActive);
    }

    [Fact]
    public void Running_timer_clears_an_active_reminder()
    {
        Advance(Interval);

        _reminder.SetTimerRunning(true);

        Assert.False(_reminder.IsActive);
        Assert.Equal(TimeSpan.Zero, _reminder.IdleTime);
    }

    [Fact]
    public void Never_due_while_the_timer_runs()
    {
        _reminder.SetTimerRunning(true);

        Advance(Interval * 3);

        Assert.Equal(0, _dueCount);
        Assert.False(_reminder.IsActive);
        Assert.Equal(TimeSpan.Zero, _reminder.IdleTime);
    }

    [Fact]
    public void Stopping_the_timer_counts_a_full_interval_from_that_moment()
    {
        _reminder.SetTimerRunning(true);
        Advance(Interval * 3);
        _reminder.SetTimerRunning(false);

        Advance(Interval - TimeSpan.FromSeconds(1));
        Assert.Equal(0, _dueCount);

        Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(1, _dueCount);
    }

    [Fact]
    public void Reporting_the_same_state_again_does_not_restart_the_count()
    {
        Advance(Interval - TimeSpan.FromSeconds(1));

        _reminder.SetTimerRunning(false);
        Advance(TimeSpan.FromSeconds(1));

        Assert.Equal(1, _dueCount);
    }

    [Fact]
    public void Reporting_the_same_state_again_does_not_clear_an_active_reminder()
    {
        Advance(Interval);

        _reminder.SetTimerRunning(false);

        Assert.True(_reminder.IsActive);
    }

    [Fact]
    public void Dismissing_clears_the_reminder()
    {
        Advance(Interval);

        _reminder.Dismiss();

        Assert.False(_reminder.IsActive);
    }

    [Fact]
    public void Next_reminder_after_dismissing_is_a_full_interval_from_then()
    {
        Advance(Interval);
        Advance(Interval - TimeSpan.FromSeconds(1));

        _reminder.Dismiss();

        Advance(Interval - TimeSpan.FromSeconds(1));
        Assert.Equal(1, _dueCount);
        Assert.False(_reminder.IsActive);

        Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(2, _dueCount);
        Assert.True(_reminder.IsActive);
    }

    [Fact]
    public void Dismissing_does_not_reset_the_time_spent_idle()
    {
        Advance(Interval);

        _reminder.Dismiss();

        Assert.Equal(Interval, _reminder.IdleTime);
    }

    [Fact]
    public void Dismissing_when_nothing_is_showing_does_not_delay_the_reminder()
    {
        Advance(Interval - TimeSpan.FromSeconds(1));

        _reminder.Dismiss();

        Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(1, _dueCount);
    }

    [Fact]
    public void Never_due_while_the_user_is_looking()
    {
        _reminder.SetUserIsLooking(true);

        Advance(Interval * 3);

        Assert.Equal(0, _dueCount);
        Assert.False(_reminder.IsActive);
    }

    [Fact]
    public void Looking_away_counts_a_full_interval_from_that_moment()
    {
        _reminder.SetUserIsLooking(true);
        Advance(Interval * 3);

        _reminder.SetUserIsLooking(false);
        Advance(Interval - TimeSpan.FromSeconds(1));
        Assert.Equal(0, _dueCount);

        Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(1, _dueCount);
        Assert.True(_reminder.IsActive);
    }

    [Fact]
    public void Looking_clears_an_active_reminder()
    {
        Advance(Interval);

        _reminder.SetUserIsLooking(true);

        Assert.False(_reminder.IsActive);
    }

    [Fact]
    public void Looking_away_briefly_does_not_bring_a_reminder_forward()
    {
        Advance(Interval - TimeSpan.FromSeconds(1));

        _reminder.SetUserIsLooking(true);
        _reminder.SetUserIsLooking(false);
        Advance(TimeSpan.FromSeconds(1));

        Assert.Equal(0, _dueCount);
    }

    [Fact]
    public void Time_spent_looking_still_counts_as_idle_time()
    {
        _reminder.SetUserIsLooking(true);

        Advance(Interval);

        Assert.Equal(Interval, _reminder.IdleTime);
    }

    [Fact]
    public void Timer_stopped_while_looking_stays_quiet_until_a_full_interval_after_looking_away()
    {
        _reminder.SetUserIsLooking(true);
        _reminder.SetTimerRunning(true);
        Advance(Interval);
        _reminder.SetTimerRunning(false);
        Advance(Interval * 2);
        Assert.Equal(0, _dueCount);

        _reminder.SetUserIsLooking(false);
        Advance(Interval);

        Assert.Equal(1, _dueCount);
    }

    [Fact]
    public void Looking_while_the_timer_runs_does_not_start_the_idle_count()
    {
        _reminder.SetTimerRunning(true);
        _reminder.SetUserIsLooking(true);
        _reminder.SetUserIsLooking(false);

        Advance(Interval * 2);

        Assert.Equal(0, _dueCount);
        Assert.Equal(TimeSpan.Zero, _reminder.IdleTime);
    }

    [Fact]
    public void Never_due_while_the_user_is_away()
    {
        _reminder.SetUserIsAway(true);

        Advance(Interval * 3);

        Assert.Equal(0, _dueCount);
        Assert.False(_reminder.IsActive);
    }

    [Fact]
    public void Going_away_clears_an_active_reminder()
    {
        Advance(Interval);

        _reminder.SetUserIsAway(true);

        Assert.False(_reminder.IsActive);
    }

    [Fact]
    public void Coming_back_counts_a_full_interval_from_that_moment()
    {
        _reminder.SetUserIsAway(true);
        Advance(Interval * 3);

        _reminder.SetUserIsAway(false);
        Advance(Interval - TimeSpan.FromSeconds(1));
        Assert.Equal(0, _dueCount);

        Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(1, _dueCount);
        Assert.True(_reminder.IsActive);
    }

    [Fact]
    public void Timer_that_stops_while_the_user_is_away_stays_quiet_until_they_are_back()
    {
        _reminder.SetTimerRunning(true);
        _reminder.SetUserIsAway(true);
        Advance(Interval);
        _reminder.SetTimerRunning(false);
        Advance(Interval * 2);
        Assert.Equal(0, _dueCount);

        _reminder.SetUserIsAway(false);
        Advance(Interval);

        Assert.Equal(1, _dueCount);
    }

    [Fact]
    public void Looking_away_while_the_user_is_away_does_not_bring_reminders_back()
    {
        _reminder.SetUserIsLooking(true);
        _reminder.SetUserIsAway(true);
        _reminder.SetUserIsLooking(false);

        Advance(Interval * 2);

        Assert.Equal(0, _dueCount);
    }

    [Fact]
    public void A_long_sleep_produces_one_reminder_not_a_burst()
    {
        Advance(Interval * 10);

        Assert.Equal(1, _dueCount);
    }

    [Fact]
    public void Next_reminder_after_a_long_sleep_is_one_interval_later()
    {
        Advance(Interval * 10);

        Advance(Interval - TimeSpan.FromSeconds(1));
        Assert.Equal(1, _dueCount);

        Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(2, _dueCount);
    }

    [Fact]
    public void Clock_set_backwards_is_ignored()
    {
        var clock = new AdjustableClock();
        var reminder = new IdleReminder(Interval, clock);

        clock.Now += TimeSpan.FromMinutes(4);
        reminder.Tick();
        clock.Now -= TimeSpan.FromHours(1);
        reminder.Tick();
        Assert.Equal(TimeSpan.FromMinutes(4), reminder.IdleTime);

        clock.Now += TimeSpan.FromMinutes(1);
        reminder.Tick();
        Assert.True(reminder.IsActive);
    }

    [Fact]
    public void Changed_interval_applies_from_now()
    {
        Advance(TimeSpan.FromMinutes(4));

        _reminder.ChangeInterval(TimeSpan.FromMinutes(10));

        Advance(TimeSpan.FromMinutes(10) - TimeSpan.FromSeconds(1));
        Assert.Equal(0, _dueCount);

        Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(1, _dueCount);
    }

    [Fact]
    public void Changing_the_interval_leaves_an_active_reminder_showing()
    {
        Advance(Interval);

        _reminder.ChangeInterval(TimeSpan.FromMinutes(10));

        Assert.True(_reminder.IsActive);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Rejects_an_invalid_interval(int seconds)
    {
        var invalid = TimeSpan.FromSeconds(seconds);

        Assert.Throws<ArgumentOutOfRangeException>(() => new IdleReminder(invalid, _time));
        Assert.Throws<ArgumentOutOfRangeException>(() => _reminder.ChangeInterval(invalid));
    }

    /// <summary>FakeTimeProvider refuses to go backwards, which is exactly the case under test.</summary>
    private sealed class AdjustableClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
