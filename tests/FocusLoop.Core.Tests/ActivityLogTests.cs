using FocusLoop.Core;

namespace FocusLoop.Core.Tests;

public sealed class ActivityLogTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "FocusLoopTests", Guid.NewGuid().ToString("N"));
    private readonly string _path;

    public ActivityLogTests()
    {
        _path = Path.Combine(_directory, "nested", "history.jsonl");
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, recursive: true);
    }

    private static ActivityEntry Entry(int minute = 0, Phase phase = Phase.Work, ActivityOutcome outcome = ActivityOutcome.Completed)
    {
        var start = new DateTimeOffset(2026, 12, 25, 9, minute, 0, TimeSpan.FromHours(8));
        return new ActivityEntry(phase, start, start.AddMinutes(25), TimeSpan.FromMinutes(25), outcome);
    }

    private void WriteRaw(string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        File.WriteAllText(_path, text);
    }

    [Fact]
    public void Missing_file_is_an_empty_history()
    {
        Assert.Empty(new ActivityLog(_path).Load());
    }

    [Fact]
    public void Entries_round_trip()
    {
        var log = new ActivityLog(_path);
        var entry = Entry(phase: Phase.LongBreak, outcome: ActivityOutcome.Skipped);

        log.Append(entry);

        Assert.Equal(entry, Assert.Single(log.Load()));
    }

    [Fact]
    public void Entries_come_back_oldest_first()
    {
        var log = new ActivityLog(_path);
        log.Append(Entry(30));
        log.Append(Entry(10));

        Assert.Equal([10, 30], log.Load().Select(e => e.StartedAt.Minute));
    }

    [Fact]
    public void The_day_stays_the_users_local_day_whatever_the_offset()
    {
        var late = new DateTimeOffset(2026, 12, 25, 23, 30, 0, TimeSpan.FromHours(-8));
        var log = new ActivityLog(_path);
        log.Append(new ActivityEntry(Phase.Work, late, late, TimeSpan.FromMinutes(25), ActivityOutcome.Completed));

        Assert.Equal(new DateOnly(2026, 12, 25), Assert.Single(log.Load()).Day);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{\"phase\":\"Work\"}")]
    [InlineData("[1,2,3]")]
    [InlineData("{\"phase\":\"Nap\",\"started\":\"2026-12-25T09:00:00+08:00\",\"ended\":\"2026-12-25T09:25:00+08:00\",\"seconds\":1500,\"outcome\":\"Completed\"}")]
    [InlineData("{\"phase\":\"Work\",\"started\":\"whenever\",\"ended\":\"2026-12-25T09:25:00+08:00\",\"seconds\":1500,\"outcome\":\"Completed\"}")]
    [InlineData("{\"phase\":\"Work\",\"started\":\"2026-12-25T09:00:00+08:00\",\"ended\":\"2026-12-25T09:25:00+08:00\",\"seconds\":-5,\"outcome\":\"Completed\"}")]
    [InlineData("{\"phase\":\"Work\",\"started\":\"2026-12-25T09:00:00+08:00\",\"ended\":\"2026-12-25T09:25:00+08:00\",\"seconds\":\"lots\",\"outcome\":\"Completed\"}")]
    public void A_damaged_line_costs_only_that_entry(string damaged)
    {
        var log = new ActivityLog(_path);
        log.Append(Entry(10));
        File.AppendAllText(_path, damaged + Environment.NewLine);
        log.Append(Entry(30));

        Assert.Equal(2, log.Load().Count);
    }

    [Fact]
    public void Appending_after_a_cut_off_line_keeps_the_new_entry_intact()
    {
        WriteRaw("{\"phase\":\"Work\",\"star");
        var log = new ActivityLog(_path);

        log.Append(Entry());

        Assert.Single(log.Load());
    }

    [Fact]
    public void Appending_to_an_unwritable_location_does_not_throw()
    {
        Directory.CreateDirectory(_path); // A directory where the file should be.
        var log = new ActivityLog(_path);

        log.Append(Entry());

        Assert.Empty(log.Load());
    }
}
