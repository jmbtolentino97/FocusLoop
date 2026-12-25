using FocusLoop.Core;

namespace FocusLoop.Core.Tests;

public class TimerSettingsTests
{
    [Fact]
    public void Defaults_AreClassicPomodoro()
    {
        var s = new TimerSettings();
        Assert.Equal(TimeSpan.FromMinutes(25), s.WorkDuration);
        Assert.Equal(TimeSpan.FromMinutes(5), s.ShortBreakDuration);
        Assert.Equal(TimeSpan.FromMinutes(15), s.LongBreakDuration);
        Assert.Equal(4, s.SessionsBeforeLongBreak);
        Assert.False(s.AutoStartWork);
        Assert.False(s.AutoStartBreak);
    }

    [Fact]
    public void RejectsOutOfRangeValues()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TimerSettings { WorkDuration = TimeSpan.Zero });
        Assert.Throws<ArgumentOutOfRangeException>(() => new TimerSettings { ShortBreakDuration = TimeSpan.FromSeconds(-1) });
        Assert.Throws<ArgumentOutOfRangeException>(() => new TimerSettings { LongBreakDuration = TimeSpan.FromHours(25) });
        Assert.Throws<ArgumentOutOfRangeException>(() => new TimerSettings { SessionsBeforeLongBreak = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new TimerSettings { SessionsBeforeLongBreak = 100 });
    }

    [Fact]
    public void AcceptsBoundaryValues()
    {
        var s = new TimerSettings
        {
            WorkDuration = TimerSettings.MinDuration,
            LongBreakDuration = TimerSettings.MaxDuration,
            SessionsBeforeLongBreak = TimerSettings.MinSessionsBeforeLongBreak,
        };
        Assert.Equal(TimerSettings.MinDuration, s.WorkDuration);
        Assert.Equal(TimerSettings.MaxDuration, s.LongBreakDuration);
    }

    [Fact]
    public void DurationOf_And_AutoStarts_MapPhases()
    {
        var s = new TimerSettings { AutoStartBreak = true };
        Assert.Equal(s.WorkDuration, s.DurationOf(Phase.Work));
        Assert.Equal(s.ShortBreakDuration, s.DurationOf(Phase.ShortBreak));
        Assert.Equal(s.LongBreakDuration, s.DurationOf(Phase.LongBreak));
        Assert.False(s.AutoStarts(Phase.Work));
        Assert.True(s.AutoStarts(Phase.ShortBreak));
        Assert.True(s.AutoStarts(Phase.LongBreak));
    }
}
