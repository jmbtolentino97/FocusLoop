using System.Globalization;

namespace FocusLoop.Core;

/// <summary>Human-friendly duration text: "mm:ss" below one hour, "h:mm:ss" from one hour up.</summary>
public static class DurationFormat
{
    /// <summary>
    /// Formats a duration, rounding partial seconds up so a countdown shows "25:00" at the start
    /// and only reaches "00:00" when the time is actually up. Negative values format as zero.
    /// </summary>
    public static string Format(TimeSpan duration)
    {
        var ticks = Math.Max(0, duration.Ticks);
        var totalSeconds = (ticks + TimeSpan.TicksPerSecond - 1) / TimeSpan.TicksPerSecond;
        var hours = totalSeconds / 3600;
        var minutes = totalSeconds / 60 % 60;
        var seconds = totalSeconds % 60;
        return hours > 0
            ? string.Create(CultureInfo.InvariantCulture, $"{hours}:{minutes:00}:{seconds:00}")
            : string.Create(CultureInfo.InvariantCulture, $"{minutes:00}:{seconds:00}");
    }

    /// <summary>
    /// Parses "m" (whole minutes), "m:ss" or "h:mm:ss". Minutes may exceed 59 in the "m" and "m:ss"
    /// forms (e.g. "90:00"); seconds must be below 60, and so must minutes in the "h:mm:ss" form.
    /// </summary>
    public static bool TryParse(string? text, out TimeSpan duration)
    {
        duration = default;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var parts = text.Trim().Split(':');
        if (parts.Length > 3)
            return false;

        var values = new long[parts.Length];
        for (var i = 0; i < parts.Length; i++)
        {
            // Bounded length keeps the arithmetic below far from overflow.
            if (parts[i].Length is 0 or > 6 || !parts[i].All(char.IsAsciiDigit))
                return false;
            values[i] = long.Parse(parts[i], CultureInfo.InvariantCulture);
        }

        long totalSeconds;
        switch (values.Length)
        {
            case 1:
                totalSeconds = values[0] * 60;
                break;
            case 2:
                if (values[1] >= 60) return false;
                totalSeconds = values[0] * 60 + values[1];
                break;
            default:
                if (values[1] >= 60 || values[2] >= 60) return false;
                totalSeconds = values[0] * 3600 + values[1] * 60 + values[2];
                break;
        }

        duration = TimeSpan.FromSeconds(totalSeconds);
        return true;
    }

    /// <summary>
    /// Time left for glancing at: without ticking seconds ("25m", "1h 30m") until the last minute, which counts down in full
    /// ("01:00", "00:59"). Rounds up, so a fresh 25-minute session reads "25m", and the text only changes once a minute
    /// before that.
    /// </summary>
    public static string FormatCalm(TimeSpan duration)
    {
        if (duration <= TimeSpan.FromMinutes(1))
            return Format(duration);

        var minutes = (long)Math.Ceiling(duration.TotalMinutes);
        return (minutes / 60, minutes % 60) switch
        {
            (0, var m) => string.Create(CultureInfo.InvariantCulture, $"{m}m"),
            (var h, 0) => string.Create(CultureInfo.InvariantCulture, $"{h}h"),
            (var h, var m) => string.Create(CultureInfo.InvariantCulture, $"{h}h {m}m"),
        };
    }

    /// <summary>Words rather than digits, for settings: "25 min", "1 hr 30 min", "45 sec".</summary>
    public static string FormatFriendly(TimeSpan duration)
    {
        var total = (long)Math.Ceiling(Math.Max(0, duration.TotalSeconds));
        var parts = new List<string>(3);
        if (total >= 3600)
            parts.Add(string.Create(CultureInfo.InvariantCulture, $"{total / 3600} hr"));
        if (total / 60 % 60 > 0)
            parts.Add(string.Create(CultureInfo.InvariantCulture, $"{total / 60 % 60} min"));
        if (total % 60 > 0 || parts.Count == 0)
            parts.Add(string.Create(CultureInfo.InvariantCulture, $"{total % 60} sec"));
        return string.Join(' ', parts);
    }

    /// <summary>
    /// Parses anything <see cref="TryParse"/> does, plus durations in words: "45 sec", "90s", "25m", "1h 30m", "1 hr 30 min".
    /// </summary>
    public static bool TryParseFriendly(string? text, out TimeSpan duration)
    {
        if (TryParse(text, out duration))
            return true;

        duration = TimeSpan.Zero;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var matches = WordsPattern.Matches(text);
        // Every character must belong to a match, so that "5 min or so" isn't quietly read as 5 minutes.
        if (matches.Count == 0 || matches.Sum(m => m.Length) != text.Length)
            return false;

        var total = TimeSpan.Zero;
        foreach (var match in matches.Cast<System.Text.RegularExpressions.Match>())
        {
            if (!long.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var amount)
                || amount > MaxWordAmount)
                return false;
            total += char.ToLowerInvariant(match.Groups[2].Value[0]) switch
            {
                'h' => TimeSpan.FromHours(amount),
                'm' => TimeSpan.FromMinutes(amount),
                _ => TimeSpan.FromSeconds(amount),
            };
        }
        duration = total;
        return true;
    }

    private const long MaxWordAmount = 1_000_000; // Far beyond any valid duration, and safe to add up.

    private static readonly System.Text.RegularExpressions.Regex WordsPattern = new(
        @"\s*(\d+)\s*(hours?|hrs?|h|minutes?|mins?|m|seconds?|secs?|s)(?![a-z])\s*",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);
}
