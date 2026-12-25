using FocusLoop.Core;

namespace FocusLoop.Core.Tests;

public class BreakNoticeTests
{
    private static readonly TimeSpan Session = TimeSpan.FromMinutes(25);
    private static readonly TimeSpan Lead = TimeSpan.FromMinutes(1);

    [Fact]
    public void Intensity_is_zero_before_the_notice_begins()
    {
        Assert.Equal(0, BreakNotice.Intensity(Session, Session, Lead));
        Assert.Equal(0, BreakNotice.Intensity(TimeSpan.FromSeconds(61), Session, Lead));
        Assert.Equal(0, BreakNotice.Intensity(TimeSpan.FromSeconds(60), Session, Lead));
    }

    [Fact]
    public void Intensity_rises_steadily_to_one_at_the_end()
    {
        Assert.Equal(0.5, BreakNotice.Intensity(TimeSpan.FromSeconds(30), Session, Lead), precision: 6);
        Assert.Equal(0.75, BreakNotice.Intensity(TimeSpan.FromSeconds(15), Session, Lead), precision: 6);
        Assert.Equal(1, BreakNotice.Intensity(TimeSpan.Zero, Session, Lead));
    }

    [Fact]
    public void Lead_time_decides_when_the_notice_begins()
    {
        var lead = TimeSpan.FromMinutes(5);

        Assert.Equal(0, BreakNotice.Intensity(lead, Session, lead));
        Assert.Equal(0.5, BreakNotice.Intensity(TimeSpan.FromSeconds(150), Session, lead), precision: 6);
    }

    [Fact]
    public void Session_shorter_than_the_lead_has_the_notice_throughout()
    {
        var session = TimeSpan.FromSeconds(10);

        Assert.Equal(0, BreakNotice.Intensity(session, session, Lead));
        Assert.Equal(0.5, BreakNotice.Intensity(TimeSpan.FromSeconds(5), session, Lead), precision: 6);
        Assert.Equal(1, BreakNotice.Intensity(TimeSpan.Zero, session, Lead));
    }

    [Fact]
    public void Intensity_stays_in_range_if_time_overruns()
    {
        Assert.Equal(1, BreakNotice.Intensity(TimeSpan.FromSeconds(-5), Session, Lead));
    }
}
