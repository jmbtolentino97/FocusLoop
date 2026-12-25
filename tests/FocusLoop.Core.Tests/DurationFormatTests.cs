using FocusLoop.Core;

namespace FocusLoop.Core.Tests;

public class DurationFormatTests
{
    [Theory]
    [InlineData(0, "00:00")]
    [InlineData(-5, "00:00")]
    [InlineData(59, "00:59")]
    [InlineData(25 * 60, "25:00")]
    [InlineData(59 * 60 + 59, "59:59")]
    [InlineData(3600, "1:00:00")]
    [InlineData(90 * 60 + 5, "1:30:05")]
    [InlineData(24 * 3600, "24:00:00")]
    public void Format_WholeSeconds(int seconds, string expected) =>
        Assert.Equal(expected, DurationFormat.Format(TimeSpan.FromSeconds(seconds)));

    [Fact]
    public void Format_RoundsPartialSecondsUp()
    {
        Assert.Equal("00:01", DurationFormat.Format(TimeSpan.FromTicks(1)));
        Assert.Equal("25:00", DurationFormat.Format(TimeSpan.FromMinutes(25) - TimeSpan.FromMilliseconds(1)));
    }

    [Theory]
    [InlineData("25", 25 * 60)]
    [InlineData(" 25 ", 25 * 60)]
    [InlineData("25:00", 25 * 60)]
    [InlineData("5:30", 5 * 60 + 30)]
    [InlineData("90:00", 90 * 60)]
    [InlineData("0:45", 45)]
    [InlineData("1:30:00", 90 * 60)]
    [InlineData("01:05:09", 3600 + 5 * 60 + 9)]
    [InlineData("0", 0)]
    public void TryParse_Valid(string text, int expectedSeconds)
    {
        Assert.True(DurationFormat.TryParse(text, out var duration));
        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), duration);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    [InlineData("-5")]
    [InlineData("+5")]
    [InlineData("5.5")]
    [InlineData("5:60")]
    [InlineData("1:60:00")]
    [InlineData("1:00:60")]
    [InlineData("1:2:3:4")]
    [InlineData(":30")]
    [InlineData("5:")]
    [InlineData("9999999")]
    [InlineData("٣")] // non-ASCII digit
    public void TryParse_Invalid(string? text) => Assert.False(DurationFormat.TryParse(text, out _));

    [Theory]
    [InlineData(1)]
    [InlineData(59)]
    [InlineData(25 * 60)]
    [InlineData(3600)]
    [InlineData(24 * 3600)]
    public void FormatThenParse_RoundTrips(int seconds)
    {
        var original = TimeSpan.FromSeconds(seconds);
        Assert.True(DurationFormat.TryParse(DurationFormat.Format(original), out var parsed));
        Assert.Equal(original, parsed);
    }

    [Theory]
    [InlineData(1, "1 sec")]
    [InlineData(45, "45 sec")]
    [InlineData(60, "1 min")]
    [InlineData(90, "1 min 30 sec")]
    [InlineData(1500, "25 min")]
    [InlineData(3600, "1 hr")]
    [InlineData(5400, "1 hr 30 min")]
    [InlineData(3605, "1 hr 5 sec")]
    [InlineData(86400, "24 hr")]
    [InlineData(0, "0 sec")]
    public void FormatFriendly_uses_words(int seconds, string expected)
    {
        Assert.Equal(expected, DurationFormat.FormatFriendly(TimeSpan.FromSeconds(seconds)));
    }

    [Theory]
    [InlineData("25", 1500)]
    [InlineData("25:00", 1500)]
    [InlineData("1:30:00", 5400)]
    [InlineData("45 sec", 45)]
    [InlineData("45s", 45)]
    [InlineData("45 seconds", 45)]
    [InlineData("25m", 1500)]
    [InlineData("25 min", 1500)]
    [InlineData("25 MINUTES", 1500)]
    [InlineData("1h", 3600)]
    [InlineData("2 hours", 7200)]
    [InlineData("1h 30m", 5400)]
    [InlineData("1hr30min", 5400)]
    [InlineData("1 hr 30 min", 5400)]
    [InlineData("1 min 30 sec", 90)]
    [InlineData("  5 min  ", 300)]
    public void TryParseFriendly_accepts_natural_forms(string text, int expectedSeconds)
    {
        Assert.True(DurationFormat.TryParseFriendly(text, out var duration));
        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), duration);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("soon")]
    [InlineData("5 min or so")]
    [InlineData("about 5 min")]
    [InlineData("min")]
    [InlineData("5 weeks")]
    [InlineData("99999999999999999999 min")]
    public void TryParseFriendly_rejects_everything_else(string? text)
    {
        Assert.False(DurationFormat.TryParseFriendly(text, out _));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(45)]
    [InlineData(90)]
    [InlineData(1500)]
    [InlineData(5400)]
    [InlineData(3605)]
    public void FormatFriendly_round_trips(int seconds)
    {
        var text = DurationFormat.FormatFriendly(TimeSpan.FromSeconds(seconds));

        Assert.True(DurationFormat.TryParseFriendly(text, out var parsed));
        Assert.Equal(TimeSpan.FromSeconds(seconds), parsed);
    }

    [Theory]
    [InlineData(1500, "25m")]
    [InlineData(1499, "25m")]
    [InlineData(1441, "25m")]
    [InlineData(1440, "24m")]
    [InlineData(61, "2m")]
    [InlineData(60, "01:00")]
    [InlineData(59, "00:59")]
    [InlineData(10, "00:10")]
    [InlineData(1, "00:01")]
    [InlineData(0, "00:00")]
    [InlineData(-5, "00:00")]
    [InlineData(3600, "1h")]
    [InlineData(3540, "59m")]
    [InlineData(3541, "1h")]
    [InlineData(3601, "1h 1m")]
    [InlineData(5400, "1h 30m")]
    [InlineData(86400, "24h")]
    public void FormatCalm_shows_seconds_only_in_the_last_minute(int seconds, string expected)
    {
        Assert.Equal(expected, DurationFormat.FormatCalm(TimeSpan.FromSeconds(seconds)));
    }

    [Fact]
    public void FormatCalm_only_changes_once_a_minute()
    {
        var texts = Enumerable.Range(0, 60).Select(s => DurationFormat.FormatCalm(TimeSpan.FromSeconds(1441 + s))).Distinct();

        Assert.Single(texts);
    }
}
