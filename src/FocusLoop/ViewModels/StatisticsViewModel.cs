using System.Globalization;
using FocusLoop.Controls;
using FocusLoop.Core;

namespace FocusLoop.ViewModels;

/// <summary>One line of the recent activity list: the chart's figures in a form that doesn't need a pointer.</summary>
public sealed record ActivityRow(string Title, string Time, string Outcome, string When, bool IsFocus, bool IsShortBreak, bool IsLongBreak);

/// <summary>A snapshot of the history, taken when the window opens.</summary>
public sealed class StatisticsViewModel : ObservableObject
{
    private const int WeekDays = 7;
    private const int MonthDays = 30;
    private const int MaxRecentRows = 100;

    private readonly IReadOnlyList<ActivityEntry> _entries;
    private readonly DateOnly _today;

    public StatisticsViewModel(IReadOnlyList<ActivityEntry> entries, DateTimeOffset now)
    {
        _entries = entries;
        _today = DateOnly.FromDateTime(now.DateTime);

        var today = ActivityStats.Daily(entries, _today, 1).Single();
        TodayFocus = StatisticsFormat.Time(today.Focus);
        TodaySessions = today.Sessions.ToString(CultureInfo.CurrentCulture);
        Streak = StatisticsFormat.Days(ActivityStats.Streak(entries, _today));
        HasHistory = entries.Any(e => e.Phase == Phase.Work);
        Recent = entries.Reverse().Take(MaxRecentRows).Select(e => Row(e, _today)).ToArray();
        ShowWeek = true;
    }

    public string TodayFocus { get; }
    public string TodaySessions { get; }
    public string Streak { get; }
    public bool HasHistory { get; }
    public IReadOnlyList<ActivityRow> Recent { get; }

    public bool ShowWeek
    {
        get;
        set
        {
            if (SetProperty(ref field, value) && value)
                Refresh(WeekDays);
        }
    }

    public bool ShowMonth
    {
        get;
        set
        {
            if (SetProperty(ref field, value) && value)
                Refresh(MonthDays);
        }
    }

    public IReadOnlyList<DayTotal> Days { get; private set => SetProperty(ref field, value); } = [];
    public string RangeFocus { get; private set => SetProperty(ref field, value); } = "";
    public string AverageFocus { get; private set => SetProperty(ref field, value); } = "";
    public string RangeTitle { get; private set => SetProperty(ref field, value); } = "";

    private void Refresh(int days)
    {
        Days = ActivityStats.Daily(_entries, _today, days);
        RangeFocus = StatisticsFormat.Time(TimeSpan.FromTicks(Days.Sum(d => d.Focus.Ticks)));
        AverageFocus = StatisticsFormat.Time(ActivityStats.AveragePerActiveDay(Days));
        RangeTitle = string.Create(CultureInfo.CurrentCulture, $"Focus time, last {days} days");
    }

    private static ActivityRow Row(ActivityEntry entry, DateOnly today)
    {
        var when = entry.EndedAt.DateTime;
        var day = entry.Day == today ? "Today"
            : entry.Day == today.AddDays(-1) ? "Yesterday"
            : when.ToString("MMM d", CultureInfo.CurrentCulture);
        return new ActivityRow(
            entry.Phase.DisplayName(),
            StatisticsFormat.Time(entry.Active),
            entry.Outcome.ToString(),
            $"{day}, {when.ToString("t", CultureInfo.CurrentCulture)}",
            entry.Phase == Phase.Work,
            entry.Phase == Phase.ShortBreak,
            entry.Phase == Phase.LongBreak);
    }
}
