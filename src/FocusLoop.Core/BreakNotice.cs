namespace FocusLoop.Core;

/// <summary>When the "break is near" notice shows during a focus session, and how strong it is by now.</summary>
public static class BreakNotice
{
    /// <summary>How long before the end of a session the notice begins, unless the user changes it.</summary>
    public static readonly TimeSpan DefaultLead = TimeSpan.FromMinutes(1);

    /// <summary>0 until the notice begins, rising steadily to 1 as the session ends.</summary>
    /// <param name="remaining">Time left in the session.</param>
    /// <param name="phaseDuration">The session's length. A session shorter than the lead has the notice throughout.</param>
    /// <param name="lead">How long before the end the notice begins.</param>
    public static double Intensity(TimeSpan remaining, TimeSpan phaseDuration, TimeSpan lead)
    {
        var effectiveLead = lead < phaseDuration ? lead : phaseDuration;
        return effectiveLead <= TimeSpan.Zero ? 0 : Math.Clamp(1 - remaining / effectiveLead, 0, 1);
    }
}
