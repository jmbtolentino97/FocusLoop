using FocusLoop.Core;

namespace FocusLoop.Core.Tests;

public class ActivityStatsTests
{
    private static readonly DateOnly Today = new(2026, 12, 25);

    private static ActivityEntry Entry(int daysAgo, int minutes = 25, Phase phase = Phase.Work, ActivityOutcome outcome = ActivityOutcome.Completed)
    {
        var end = new DateTimeOffset(Today.AddDays(-daysAgo).ToDateTime(new TimeOnly(12, 0)), TimeSpan.FromHours(8));
        return new ActivityEntry(phase, end.AddMinutes(-minutes), end, TimeSpan.FromMinutes(minutes), outcome);
    }

    [Fact]
    public void Daily_includes_empty_days_oldest_first()
    {
        var days = ActivityStats.Daily([Entry(1)], Today, 3);

        Assert.Equal([Today.AddDays(-2), Today.AddDays(-1), Today], days.Select(d => d.Day));
        Assert.Equal([0.0, 25.0, 0.0], days.Select(d => d.Focus.TotalMinutes));
    }

    [Fact]
    public void Daily_adds_up_a_day()
    {
        var day = ActivityStats.Daily([Entry(0), Entry(0, 10)], Today, 1).Single();

        Assert.Equal(TimeSpan.FromMinutes(35), day.Focus);
        Assert.Equal(2, day.Sessions);
    }

    [Fact]
    public void Partial_sessions_count_as_time_but_not_as_sessions()
    {
        var day = ActivityStats.Daily([Entry(0), Entry(0, 10, outcome: ActivityOutcome.Skipped), Entry(0, 5, outcome: ActivityOutcome.Interrupted)], Today, 1).Single();

        Assert.Equal(TimeSpan.FromMinutes(40), day.Focus);
        Assert.Equal(1, day.Sessions);
    }

    [Theory]
    [InlineData(Phase.ShortBreak)]
    [InlineData(Phase.LongBreak)]
    public void Breaks_are_not_focus_time(Phase phase)
    {
        var day = ActivityStats.Daily([Entry(0, phase: phase)], Today, 1).Single();

        Assert.Equal(TimeSpan.Zero, day.Focus);
        Assert.Equal(0, day.Sessions);
    }

    [Fact]
    public void Daily_leaves_out_days_outside_the_range()
    {
        var days = ActivityStats.Daily([Entry(7), Entry(-1)], Today, 7);

        Assert.All(days, d => Assert.Equal(TimeSpan.Zero, d.Focus));
    }

    [Fact]
    public void A_session_counts_towards_the_day_it_ended()
    {
        var end = new DateTimeOffset(2026, 12, 25, 0, 10, 0, TimeSpan.FromHours(8));
        var entry = new ActivityEntry(Phase.Work, end.AddMinutes(-25), end, TimeSpan.FromMinutes(25), ActivityOutcome.Completed);

        Assert.Equal(Today, entry.Day);
    }

    [Fact]
    public void No_history_is_no_streak()
    {
        Assert.Equal(0, ActivityStats.Streak([], Today));
    }

    [Fact]
    public void Streak_counts_consecutive_days_ending_today()
    {
        Assert.Equal(3, ActivityStats.Streak([Entry(0), Entry(1), Entry(2), Entry(4)], Today));
    }

    [Fact]
    public void Streak_survives_a_today_with_nothing_yet()
    {
        Assert.Equal(2, ActivityStats.Streak([Entry(1), Entry(2)], Today));
    }

    [Fact]
    public void Streak_ends_after_a_full_day_missed()
    {
        Assert.Equal(0, ActivityStats.Streak([Entry(2), Entry(3)], Today));
    }

    [Fact]
    public void Breaks_do_not_keep_a_streak_going()
    {
        Assert.Equal(0, ActivityStats.Streak([Entry(0, phase: Phase.ShortBreak)], Today));
    }

    [Fact]
    public void Average_ignores_days_with_no_focus()
    {
        var days = ActivityStats.Daily([Entry(0, 30), Entry(3, 60)], Today, 7);

        Assert.Equal(TimeSpan.FromMinutes(45), ActivityStats.AveragePerActiveDay(days));
    }

    [Fact]
    public void Average_of_nothing_is_zero()
    {
        Assert.Equal(TimeSpan.Zero, ActivityStats.AveragePerActiveDay(ActivityStats.Daily([], Today, 7)));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(4, 1)]
    [InlineData(8, 2)]
    [InlineData(20, 5)]
    [InlineData(21, 10)]
    [InlineData(60, 15)]
    [InlineData(120, 30)]
    [InlineData(240, 60)]
    [InlineData(480, 120)]
    [InlineData(1440, 360)]
    public void Axis_step_gives_at_most_four_tidy_divisions(int largestMinutes, int expected)
    {
        Assert.Equal(expected, ActivityStats.AxisStepMinutes(TimeSpan.FromMinutes(largestMinutes)));
    }
}
