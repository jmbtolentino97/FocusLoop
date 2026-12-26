using FocusLoop.Core;
using Microsoft.Extensions.Time.Testing;

namespace FocusLoop.Core.Tests;

public class AppUpdaterTests
{
    private readonly FakeTimeProvider _time = new();
    private readonly FakeFeed _feed = new();
    private readonly FakeInstaller _installer = new();
    private readonly AppUpdater _updater;

    public AppUpdaterTests()
    {
        // Assembly versions have a fourth part, which release versions don't.
        _updater = new AppUpdater(new Version(1, 1, 0, 0), _feed, _installer, _time);
    }

    private sealed class FakeFeed : IReleaseFeed
    {
        public AppRelease? Latest { get; set; } = ReleaseOf("1.2.0");
        public Exception? CheckError { get; set; }
        public Exception? DownloadError { get; set; }
        public int Checks { get; private set; }
        public List<string> Downloads { get; } = [];

        /// <summary>When set, a download waits for this, or for being cancelled.</summary>
        public TaskCompletionSource? DownloadGate { get; set; }

        /// <summary>A download that finishes at the very moment it's cancelled doesn't notice the cancelling.</summary>
        public bool IgnoresCancelling { get; set; }

        public Task<AppRelease?> GetLatestAsync(CancellationToken cancellation = default)
        {
            Checks++;
            return CheckError is null ? Task.FromResult(Latest) : Task.FromException<AppRelease?>(CheckError);
        }

        public async Task DownloadInstallerAsync(AppRelease release, string path, Action<double> onProgress, CancellationToken cancellation = default)
        {
            Downloads.Add(path);
            onProgress(0.5);
            if (DownloadGate is not null)
                await (IgnoresCancelling ? DownloadGate.Task : DownloadGate.Task.WaitAsync(cancellation));
            if (DownloadError is not null)
                throw DownloadError;
            onProgress(1);
        }
    }

    private sealed class FakeInstaller : IUpdateInstaller
    {
        public bool IsSupported { get; set; } = true;
        public Exception? Error { get; set; }
        public List<(Version Version, bool Reopens)> Runs { get; } = [];

        /// <summary>Completes when the installer ends. By default it ends at once, as when the user refuses permission.</summary>
        public Task End { get; set; } = Task.CompletedTask;

        public string PathFor(AppRelease release) => release.InstallerFileName;

        public async Task RunAsync(AppRelease release, bool reopenApp)
        {
            if (Error is not null)
                throw Error;
            Runs.Add((release.Version, reopenApp));
            await End;
        }
    }

    private static AppRelease ReleaseOf(string version) => new(
        Version.Parse(version), "", new Uri("https://example.com"), new Uri("https://example.com/setup.exe"), 1, "");

    private async Task FindUpdate()
    {
        await _updater.CheckAsync();
        Assert.True(_updater.NeedsAttention);
    }

    [Fact]
    public async Task Finds_a_newer_version_without_downloading_it()
    {
        await _updater.CheckAsync();

        Assert.Equal(new Version(1, 2, 0), _updater.Release?.Version);
        Assert.True(_updater.NeedsAttention);
        Assert.Equal(UpdateStage.Idle, _updater.Stage);
        Assert.Equal(_time.GetUtcNow(), _updater.LastChecked);
        Assert.Empty(_feed.Downloads);
    }

    [Theory]
    [InlineData("1.1.0")]
    [InlineData("1.0.9")]
    [InlineData("0.9.0")]
    public async Task Does_not_offer_the_same_or_an_older_version(string version)
    {
        _feed.Latest = ReleaseOf(version);

        await _updater.CheckAsync();

        Assert.Null(_updater.Release);
        Assert.False(_updater.NeedsAttention);
    }

    [Theory]
    [InlineData("1.1.1")]
    [InlineData("1.10.0")]
    [InlineData("2.0.0")]
    public async Task Compares_versions_as_numbers(string version)
    {
        _feed.Latest = ReleaseOf(version);

        await _updater.CheckAsync();

        Assert.NotNull(_updater.Release);
    }

    [Fact]
    public async Task Nothing_published_means_nothing_to_offer()
    {
        _feed.Latest = null;

        await _updater.CheckAsync();

        Assert.False(_updater.NeedsAttention);
        Assert.Equal(UpdateProblem.None, _updater.Problem);
        Assert.NotNull(_updater.LastChecked);
    }

    [Fact]
    public void Checks_when_first_ticked_and_then_once_a_day()
    {
        _updater.Tick();
        _updater.Tick();
        Assert.Equal(1, _feed.Checks);

        _time.Advance(AppUpdater.CheckInterval - TimeSpan.FromSeconds(1));
        _updater.Tick();
        Assert.Equal(1, _feed.Checks);

        _time.Advance(TimeSpan.FromSeconds(1));
        _updater.Tick();
        Assert.Equal(2, _feed.Checks);
    }

    [Fact]
    public void Tries_again_soon_when_a_check_fails()
    {
        _feed.CheckError = new HttpRequestException("offline");
        _updater.Tick();
        Assert.Equal(UpdateProblem.CheckFailed, _updater.Problem);
        Assert.Null(_updater.LastChecked);

        _feed.CheckError = null;
        _time.Advance(AppUpdater.RetryInterval);
        _updater.Tick();

        Assert.Equal(2, _feed.Checks);
        Assert.Equal(UpdateProblem.None, _updater.Problem);
        Assert.True(_updater.NeedsAttention);
    }

    [Fact]
    public async Task A_failed_check_does_not_withdraw_an_update_already_found()
    {
        await FindUpdate();
        _feed.CheckError = new HttpRequestException("offline");

        await _updater.CheckAsync();

        Assert.True(_updater.NeedsAttention);
    }

    [Fact]
    public async Task Turning_automatic_checks_off_still_allows_checking_by_hand()
    {
        _updater.ChecksAutomatically = false;
        _updater.Tick();
        Assert.Equal(0, _feed.Checks);

        await _updater.CheckAsync();
        Assert.Equal(1, _feed.Checks);
    }

    [Fact]
    public async Task A_copy_that_was_not_installed_never_checks()
    {
        _installer.IsSupported = false;

        _updater.Tick();
        await _updater.CheckAsync();

        Assert.Equal(0, _feed.Checks);
    }

    [Fact]
    public async Task Update_now_downloads_and_then_installs_and_reopens()
    {
        await FindUpdate();
        _installer.End = new TaskCompletionSource().Task; // It closes the app, which therefore never sees it end.
        var stages = new List<UpdateStage>();
        _updater.Changed += (_, _) => stages.Add(_updater.Stage);

        _ = _updater.UpdateNowAsync();

        Assert.Equal(["FocusLoop-Setup-1.2.0.exe"], _feed.Downloads);
        Assert.Equal([(new Version(1, 2, 0), true)], _installer.Runs);
        Assert.Equal([UpdateStage.Downloading, UpdateStage.Installing], stages.Distinct());
        Assert.Equal(UpdateStage.Installing, _updater.Stage);
    }

    [Fact]
    public async Task Refusing_permission_returns_to_the_decision_and_keeps_the_download()
    {
        await FindUpdate();

        await _updater.UpdateNowAsync();
        Assert.Equal(UpdateProblem.NotInstalled, _updater.Problem);
        Assert.Equal(UpdateStage.Idle, _updater.Stage);
        Assert.True(_updater.NeedsAttention);

        await _updater.UpdateNowAsync();
        Assert.Single(_feed.Downloads);
        Assert.Equal(2, _installer.Runs.Count);
    }

    [Fact]
    public async Task An_installer_that_cannot_start_is_downloaded_again_next_time()
    {
        await FindUpdate();
        _installer.Error = new FileNotFoundException();

        await _updater.UpdateNowAsync();
        Assert.Equal(UpdateProblem.NotInstalled, _updater.Problem);

        _installer.Error = null;
        await _updater.UpdateNowAsync();
        Assert.Equal(2, _feed.Downloads.Count);
        Assert.Single(_installer.Runs);
    }

    [Fact]
    public async Task A_failed_download_installs_nothing_and_returns_to_the_decision()
    {
        await FindUpdate();
        _feed.DownloadError = new InvalidDataException("not the published file");

        await _updater.UpdateNowAsync();

        Assert.Empty(_installer.Runs);
        Assert.Equal(UpdateProblem.DownloadFailed, _updater.Problem);
        Assert.True(_updater.NeedsAttention);
    }

    [Fact]
    public async Task Update_on_close_downloads_quietly_and_installs_when_the_app_closes()
    {
        await FindUpdate();

        await _updater.UpdateOnCloseAsync();
        Assert.True(_updater.UpdatesOnClose);
        Assert.False(_updater.NeedsAttention);
        Assert.Single(_feed.Downloads);
        Assert.Empty(_installer.Runs);

        _updater.AppClosed();
        Assert.Equal([(new Version(1, 2, 0), false)], _installer.Runs);
    }

    [Fact]
    public async Task Closing_without_choosing_installs_nothing()
    {
        await FindUpdate();
        _updater.AppClosed();

        _updater.RemindLater();
        _updater.AppClosed();

        Assert.Empty(_installer.Runs);
    }

    [Fact]
    public async Task Closing_before_the_download_is_done_installs_nothing()
    {
        await FindUpdate();
        _feed.DownloadGate = new TaskCompletionSource();
        var choice = _updater.UpdateOnCloseAsync();

        _updater.AppClosed();
        await choice;

        Assert.Empty(_installer.Runs);
    }

    [Fact]
    public async Task An_installer_that_cannot_start_does_not_stop_the_app_from_closing()
    {
        await FindUpdate();
        await _updater.UpdateOnCloseAsync();
        _installer.Error = new FileNotFoundException();

        _updater.AppClosed();

        Assert.Empty(_installer.Runs);
    }

    [Fact]
    public async Task Update_on_close_asks_again_if_the_download_fails()
    {
        await FindUpdate();
        _feed.DownloadError = new HttpRequestException("offline");

        await _updater.UpdateOnCloseAsync();

        Assert.False(_updater.UpdatesOnClose);
        Assert.True(_updater.NeedsAttention);
        Assert.Equal(UpdateProblem.DownloadFailed, _updater.Problem);
    }

    [Fact]
    public async Task Does_not_check_again_once_the_update_is_settled()
    {
        await FindUpdate();
        await _updater.UpdateOnCloseAsync();

        _time.Advance(AppUpdater.CheckInterval);
        _updater.Tick();

        Assert.Equal(1, _feed.Checks);
        Assert.True(_updater.UpdatesOnClose);
    }

    [Fact]
    public async Task Remind_later_asks_again_after_a_day()
    {
        await FindUpdate();
        _updater.RemindLater();
        Assert.False(_updater.NeedsAttention);

        _time.Advance(AppUpdater.RemindInterval - TimeSpan.FromSeconds(1));
        _updater.Tick();
        Assert.False(_updater.NeedsAttention);

        _time.Advance(TimeSpan.FromSeconds(1));
        _updater.Tick();
        Assert.True(_updater.NeedsAttention);
    }

    [Fact]
    public async Task Update_on_close_can_be_reconsidered()
    {
        await FindUpdate();
        await _updater.UpdateOnCloseAsync();

        _updater.Reconsider();

        Assert.True(_updater.NeedsAttention);
        _updater.AppClosed();
        Assert.Empty(_installer.Runs);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Cancelling_a_download_installs_nothing_even_when_it_comes_too_late(bool tooLate)
    {
        await FindUpdate();
        _feed.DownloadGate = new TaskCompletionSource();
        _feed.IgnoresCancelling = tooLate;
        var update = _updater.UpdateNowAsync();
        Assert.Equal(UpdateStage.Downloading, _updater.Stage);

        _updater.Reconsider();
        _feed.DownloadGate.TrySetResult();
        await update;

        Assert.Empty(_installer.Runs);
        Assert.Equal(UpdateStage.Idle, _updater.Stage);
        Assert.Equal(UpdateProblem.None, _updater.Problem);
        Assert.True(_updater.NeedsAttention);
    }

    [Fact]
    public async Task Putting_it_off_during_a_download_stops_the_download()
    {
        await FindUpdate();
        _feed.DownloadGate = new TaskCompletionSource();
        var update = _updater.UpdateNowAsync();

        _updater.RemindLater();
        await update;

        Assert.False(_updater.NeedsAttention);
        Assert.Empty(_installer.Runs);
    }

    [Fact]
    public async Task An_older_download_is_never_installed_in_place_of_a_newer_one()
    {
        await FindUpdate();
        await _updater.UpdateNowAsync(); // Downloaded, but not allowed to install.
        _installer.Runs.Clear();
        _feed.Latest = ReleaseOf("1.3.0");
        await _updater.CheckAsync();
        _feed.DownloadGate = new TaskCompletionSource();
        var choice = _updater.UpdateOnCloseAsync();

        _updater.AppClosed(); // Only 1.2.0 is there, and 1.3.0 was chosen.
        await choice;

        Assert.Empty(_installer.Runs);
    }

    [Fact]
    public async Task Reports_download_progress_in_whole_percents()
    {
        await FindUpdate();
        _feed.DownloadGate = new TaskCompletionSource();

        var update = _updater.UpdateNowAsync();
        Assert.Equal(0.5, _updater.DownloadProgress);

        _feed.DownloadGate.SetResult();
        await update;
        Assert.Equal(1, _updater.DownloadProgress);
    }

    [Fact]
    public async Task Ignores_a_second_click_while_an_update_is_under_way()
    {
        await FindUpdate();
        _feed.DownloadGate = new TaskCompletionSource();
        var update = _updater.UpdateNowAsync();

        await _updater.UpdateNowAsync();
        await _updater.UpdateOnCloseAsync();
        await _updater.CheckAsync();

        Assert.Single(_feed.Downloads);
        Assert.False(_updater.UpdatesOnClose);
        _feed.DownloadGate.SetResult();
        await update;
        Assert.Single(_installer.Runs);
    }
}
