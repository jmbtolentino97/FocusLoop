namespace FocusLoop.Core;

/// <summary>Focus time and completed sessions on one day.</summary>
public readonly record struct DayTotal(DateOnly Day, TimeSpan Focus, int Sessions);

/// <summary>What the history adds up to. Focus time includes skipped and interrupted sessions; "sessions" are those completed.</summary>
public static class ActivityStats
{
    /// <summary>One total per day for the <paramref name="days"/> days ending on <paramref name="lastDay"/>, oldest first, with empty days included.</summary>
    public static IReadOnlyList<DayTotal> Daily(IEnumerable<ActivityEntry> entries, DateOnly lastDay, int days)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(days);
        var firstDay = lastDay.AddDays(1 - days);
        var totals = entries
            .Where(e => e.Phase == Phase.Work && e.Day >= firstDay && e.Day <= lastDay)
            .GroupBy(e => e.Day)
            .ToDictionary(g => g.Key, g => new DayTotal(
                g.Key,
                TimeSpan.FromTicks(g.Sum(e => e.Active.Ticks)),
                g.Count(e => e.Outcome == ActivityOutcome.Completed)));

        return Enumerable.Range(0, days)
            .Select(i => firstDay.AddDays(i))
            .Select(day => totals.TryGetValue(day, out var total) ? total : new DayTotal(day, TimeSpan.Zero, 0))
            .ToArray();
    }

    /// <summary>
    /// Consecutive days with some focus time, ending today. A today with nothing yet doesn't break a streak that reached
    /// yesterday: the day isn't over.
    /// </summary>
    public static int Streak(IEnumerable<ActivityEntry> entries, DateOnly today)
    {
        var focusDays = entries.Where(e => e.Phase == Phase.Work && e.Active > TimeSpan.Zero).Select(e => e.Day).ToHashSet();
        var day = focusDays.Contains(today) ? today : today.AddDays(-1);
        var streak = 0;
        while (focusDays.Contains(day))
        {
            streak++;
            day = day.AddDays(-1);
        }
        return streak;
    }

    /// <summary>Average focus time over the days that had any, so days off don't drag it down.</summary>
    public static TimeSpan AveragePerActiveDay(IEnumerable<DayTotal> days)
    {
        var active = days.Where(d => d.Focus > TimeSpan.Zero).ToArray();
        return active.Length == 0 ? TimeSpan.Zero : TimeSpan.FromTicks(active.Sum(d => d.Focus.Ticks) / active.Length);
    }

    /// <summary>Clean axis divisions for the chart: the smallest tidy step giving at most four divisions, in minutes.</summary>
    public static int AxisStepMinutes(TimeSpan largest)
    {
        int[] steps = [1, 2, 5, 10, 15, 30, 60, 120, 180, 240, 360, 480];
        var minutes = largest.TotalMinutes;
        foreach (var step in steps)
        {
            if (minutes <= step * 4)
                return step;
        }
        return steps[^1];
    }
}
