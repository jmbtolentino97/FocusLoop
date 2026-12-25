using System.Globalization;
using FocusLoop.Core;

namespace FocusLoop.Controls;

/// <summary>How the statistics word their numbers.</summary>
public static class StatisticsFormat
{
    /// <summary>Minutes are precise enough from a minute up; only shorter stretches show seconds.</summary>
    public static string Time(TimeSpan time) =>
        DurationFormat.FormatFriendly(time < TimeSpan.FromMinutes(1) ? time : TimeSpan.FromMinutes(Math.Round(time.TotalMinutes)));

    public static string Sessions(int count) => Count(count, "session");

    public static string Days(int count) => Count(count, "day");

    private static string Count(int count, string noun) =>
        string.Create(CultureInfo.CurrentCulture, $"{count} {noun}{(count == 1 ? "" : "s")}");
}
