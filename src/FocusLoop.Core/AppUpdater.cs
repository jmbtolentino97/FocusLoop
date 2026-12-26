using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;

namespace FocusLoop.Core;

public enum UpdateStage
{
    /// <summary>Nothing is under way. A <see cref="AppUpdater.Release"/> may be waiting for the user's decision.</summary>
    Idle,
    Checking,
    Downloading,

    /// <summary>The installer is running, which starts with Windows asking for permission. Once it has that, it closes the app.</summary>
    Installing,
}

public enum UpdateProblem
{
    None,
    CheckFailed,
    DownloadFailed,

    /// <summary>The installer ended without updating anything, usually because the user didn't give permission.</summary>
    NotInstalled,
}

/// <summary>Runs downloaded installers.</summary>
public interface IUpdateInstaller
{
    /// <summary>False if this copy of the app can't be updated by an installer, because none put it there.</summary>
    bool IsSupported { get; }

    /// <summary>Where a release's installer belongs once downloaded.</summary>
    string PathFor(AppRelease release);

    /// <summary>
    /// Starts the installer before returning, after checking its fingerprint once more. The task completes when the installer
    /// ends. One that succeeds closes the running app first, so the app only sees the end of one that didn't.
    /// </summary>
    Task RunAsync(AppRelease release, bool reopenApp);
}

/// <summary>
/// Finds newer versions of the app and installs them when the user says so: now, once the app closes, or later.
/// Nothing is downloaded before they choose. Like <see cref="PomodoroTimer"/> it owns no threads: the caller invokes
/// <see cref="Tick"/>, and everything happens on the caller's thread. No method throws because of the network, the disk or
/// the installer; those end up in <see cref="Problem"/>.
/// </summary>
public sealed class AppUpdater
{
    public static readonly TimeSpan CheckInterval = TimeSpan.FromDays(1);

    /// <summary>Short, because the usual reason for failing is that the computer just started and isn't online yet.</summary>
    public static readonly TimeSpan RetryInterval = TimeSpan.FromMinutes(2);

    public static readonly TimeSpan RemindInterval = TimeSpan.FromDays(1);

    private readonly IReleaseFeed _feed;
    private readonly IUpdateInstaller _installer;
    private readonly TimeProvider _time;
    private DateTimeOffset _nextCheck = DateTimeOffset.MinValue;
    private DateTimeOffset? _remindAt;
    private CancellationTokenSource? _download;
    private AppRelease? _downloaded;

    public AppUpdater(Version currentVersion, IReleaseFeed feed, IUpdateInstaller installer, TimeProvider? time = null)
    {
        CurrentVersion = new Version(currentVersion.Major, currentVersion.Minor, Math.Max(currentVersion.Build, 0));
        _feed = feed;
        _installer = installer;
        _time = time ?? TimeProvider.System;
    }

    /// <summary>Raised after anything below changes.</summary>
    public event EventHandler? Changed;

    public Version CurrentVersion { get; }

    public bool IsSupported => _installer.IsSupported;

    /// <summary>Whether <see cref="Tick"/> looks for updates. The user can always check themselves.</summary>
    public bool ChecksAutomatically { get; set; } = true;

    public UpdateStage Stage { get; private set; }

    /// <summary>What went wrong last, until something else is tried.</summary>
    public UpdateProblem Problem { get; private set; }

    /// <summary>The newer version that was found, if any.</summary>
    public AppRelease? Release { get; private set; }

    /// <summary>The part downloaded so far, from 0 to 1.</summary>
    public double DownloadProgress { get; private set; }

    /// <summary>The user chose to update once they close the app. The installer is downloaded in the meantime.</summary>
    public bool UpdatesOnClose { get; private set; }

    public DateTimeOffset? LastChecked { get; private set; }

    /// <summary>The user has a decision to make, or is waiting for an update they asked for.</summary>
    public bool NeedsAttention => Release is not null && !UpdatesOnClose && _remindAt is null;

    /// <summary>Checks for updates when that's due, and brings up a postponed one again.</summary>
    public void Tick()
    {
        var now = _time.GetUtcNow();
        if (now >= _remindAt)
        {
            _remindAt = null;
            OnChanged();
        }
        if (ChecksAutomatically && now >= _nextCheck)
            _ = CheckAsync();
    }

    /// <summary>Looks for a newer version. Does nothing while an update is under way or already settled.</summary>
    public async Task CheckAsync()
    {
        if (!IsSupported || Stage != UpdateStage.Idle || UpdatesOnClose)
            return;

        Enter(UpdateStage.Checking);
        try
        {
            var latest = await _feed.GetLatestAsync();
            Release = latest?.Version > CurrentVersion ? latest : null;
            LastChecked = _time.GetUtcNow();
            _nextCheck = LastChecked.Value + CheckInterval;
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            Trace.TraceWarning($"Could not check for updates: {ex.Message}");
            Problem = UpdateProblem.CheckFailed;
            _nextCheck = _time.GetUtcNow() + RetryInterval;
        }
        Leave();
    }

    /// <summary>Downloads the update and runs its installer, which closes this app and opens the new version.</summary>
    public async Task UpdateNowAsync()
    {
        if (Release is not { } release || Stage != UpdateStage.Idle)
            return;

        _remindAt = null;
        UpdatesOnClose = false;
        if (await DownloadAsync(release))
        {
            Enter(UpdateStage.Installing);
            try
            {
                await _installer.RunAsync(release, reopenApp: true);
            }
            catch (Exception ex) when (IsExpected(ex))
            {
                Trace.TraceWarning($"Could not run the installer: {ex.Message}");
                _downloaded = null; // It may be missing or damaged, so another try starts with a fresh one.
            }
            Problem = UpdateProblem.NotInstalled; // Otherwise the app would be closed by now.
        }
        Leave();
    }

    /// <summary>Downloads the update now, and leaves installing it to <see cref="AppClosed"/>.</summary>
    public async Task UpdateOnCloseAsync()
    {
        if (Release is not { } release || Stage != UpdateStage.Idle)
            return;

        _remindAt = null;
        UpdatesOnClose = true;
        if (!await DownloadAsync(release))
            UpdatesOnClose = false; // Which asks the user again, saying what went wrong.
        Leave();
    }

    /// <summary>Puts the decision off for a day, or until the app is opened again. Stops a download that's under way.</summary>
    public void RemindLater()
    {
        if (Release is null || Stage == UpdateStage.Installing)
            return;

        _download?.Cancel();
        UpdatesOnClose = false;
        Problem = UpdateProblem.None;
        _remindAt = _time.GetUtcNow() + RemindInterval;
        OnChanged();
    }

    /// <summary>Returns to the decision, whatever was chosen before. Stops a download that's under way.</summary>
    public void Reconsider()
    {
        if (Stage == UpdateStage.Installing)
            return;

        _download?.Cancel();
        UpdatesOnClose = false;
        _remindAt = null;
        OnChanged();
    }

    /// <summary>
    /// The user closed the app. Starts the installer if they chose that and it's ready. If it isn't, the app offers the update
    /// again next time.
    /// </summary>
    public void AppClosed()
    {
        if (!UpdatesOnClose || _downloaded is not { } release)
        {
            _download?.Cancel();
            return;
        }

        var run = _installer.RunAsync(release, reopenApp: false);
        if (run.Exception is { } problem)
            Trace.TraceWarning($"Could not run the installer: {problem.InnerException?.Message}");
    }

    /// <summary>Returns whether the installer is there. Leaves the stage for the caller to change.</summary>
    private async Task<bool> DownloadAsync(AppRelease release)
    {
        if (_downloaded == release)
            return true;

        _downloaded = null; // An older one must not be installed in its place.
        DownloadProgress = 0;
        Enter(UpdateStage.Downloading);
        using var download = _download = new CancellationTokenSource();
        try
        {
            await _feed.DownloadInstallerAsync(release, _installer.PathFor(release), OnProgress, download.Token);
            _downloaded = release;
            return !download.IsCancellationRequested; // Cancelling can come too late to stop the download, but still counts.
        }
        catch (OperationCanceledException) when (download.IsCancellationRequested)
        {
            return false; // The user's own doing, so not a problem.
        }
        catch (Exception ex) when (IsExpected(ex))
        {
            Trace.TraceWarning($"Could not download the update: {ex.Message}");
            Problem = UpdateProblem.DownloadFailed;
            return false;
        }
        finally
        {
            _download = null;
        }
    }

    private void OnProgress(double progress)
    {
        // Whole percents only: a download arrives in hundreds of small pieces.
        if ((int)(progress * 100) == (int)(DownloadProgress * 100))
            return;
        DownloadProgress = progress;
        OnChanged();
    }

    private void Enter(UpdateStage stage)
    {
        Stage = stage;
        Problem = UpdateProblem.None;
        OnChanged();
    }

    private void Leave()
    {
        Stage = UpdateStage.Idle;
        OnChanged();
    }

    private void OnChanged() => Changed?.Invoke(this, EventArgs.Empty);

    /// <summary>Failures of the network, the disk, or starting the installer. An <see cref="HttpClient"/> reports its time limit as a cancellation.</summary>
    private static bool IsExpected(Exception ex) => ex is HttpRequestException or IOException or UnauthorizedAccessException
        or InvalidDataException or JsonException or TimeoutException or OperationCanceledException or Win32Exception;
}
