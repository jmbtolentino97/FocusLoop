using Avalonia.Threading;
using FocusLoop.Core;
using FocusLoop.Services;

namespace FocusLoop.ViewModels;

/// <summary>The words and buttons for an update, shown in the update window and in Settings. <see cref="AppUpdater"/> does the work.</summary>
public sealed class UpdateViewModel : ObservableObject
{
    // The first check waits for the app to finish opening.
    private static readonly TimeSpan FirstTickDelay = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan TickInterval = TimeSpan.FromMinutes(1);

    private const double BytesPerMegabyte = 1024 * 1024;

    private readonly AppUpdater _updater;

    public UpdateViewModel(AppUpdater updater)
    {
        _updater = updater;
        _updater.Changed += (_, _) => Refresh();

        UpdateNowCommand = new RelayCommand(() => _ = _updater.UpdateNowAsync());
        UpdateOnCloseCommand = new RelayCommand(() => _ = _updater.UpdateOnCloseAsync());
        RemindLaterCommand = new RelayCommand(_updater.RemindLater);
        ReconsiderCommand = new RelayCommand(_updater.Reconsider);
        CheckCommand = new RelayCommand(() =>
        {
            _updater.Reconsider(); // Someone who checks wants to see what's found, even if they postponed it before.
            _ = _updater.CheckAsync();
        });

        if (_updater.IsSupported)
        {
            var ticker = new DispatcherTimer { Interval = FirstTickDelay };
            ticker.Tick += (_, _) =>
            {
                ticker.Interval = TickInterval;
                _updater.Tick();
            };
            ticker.Start();
        }
        Refresh();
    }

    public RelayCommand UpdateNowCommand { get; }
    public RelayCommand UpdateOnCloseCommand { get; }
    public RelayCommand RemindLaterCommand { get; }

    /// <summary>Returns to the decision: cancels a download, or takes back "Update on close".</summary>
    public RelayCommand ReconsiderCommand { get; }
    public RelayCommand CheckCommand { get; }

    /// <summary>False for a copy that wasn't installed, such as one run from its source code, and for one from the Microsoft Store.</summary>
    public bool IsSupported => _updater.IsSupported;

    public string CurrentVersion => $"Focus Loop {_updater.CurrentVersion}";

    public bool ChecksAutomatically { get => _updater.ChecksAutomatically; set => _updater.ChecksAutomatically = value; }

    /// <summary>The user has a decision to make, or is waiting for an update they asked for.</summary>
    public bool NeedsAttention { get; private set => SetProperty(ref field, value); }

    public string Title { get; private set => SetProperty(ref field, value); } = "";
    public string Detail { get; private set => SetProperty(ref field, value); } = "";
    public string Notes { get; private set => SetProperty(ref field, value); } = "";
    public Uri? Page { get; private set => SetProperty(ref field, value); }

    /// <summary>The three choices are showing. They don't respond during a check, which takes a moment.</summary>
    public bool IsDeciding { get; private set => SetProperty(ref field, value); }
    public bool CanDecide { get; private set => SetProperty(ref field, value); }
    public string UpdateNowLabel { get; private set => SetProperty(ref field, value); } = "";

    public bool IsDownloading { get; private set => SetProperty(ref field, value); }
    public bool IsInstalling { get; private set => SetProperty(ref field, value); }
    public double DownloadProgress { get; private set => SetProperty(ref field, value); }

    /// <summary>Where things stand, for the Updates page in Settings.</summary>
    public string Status { get; private set => SetProperty(ref field, value); } = "";
    public bool CanCheck { get; private set => SetProperty(ref field, value); }
    public bool UpdatesOnClose { get; private set => SetProperty(ref field, value); }

    /// <summary>Starts the installer, if that's what the user chose to do on closing.</summary>
    public void AppClosed() => _updater.AppClosed();

    private void Refresh()
    {
        var stage = _updater.Stage;
        IsDownloading = stage == UpdateStage.Downloading;
        IsInstalling = stage == UpdateStage.Installing;
        IsDeciding = !IsDownloading && !IsInstalling;
        CanDecide = stage == UpdateStage.Idle;
        DownloadProgress = _updater.DownloadProgress;
        UpdatesOnClose = _updater.UpdatesOnClose;
        CanCheck = IsSupported && stage == UpdateStage.Idle && !UpdatesOnClose;

        if (_updater.Release is { } release)
        {
            Notes = release.Notes;
            Page = release.Page;
            Title = $"Focus Loop {release.Version} is available";
            Detail = DescribeProgress(release);
            UpdateNowLabel = _updater.Problem is UpdateProblem.DownloadFailed or UpdateProblem.NotInstalled ? "Try again" : "Update now";
        }
        Status = DescribeStatus();

        // Last, so that a window opened because of it finds everything else in place.
        NeedsAttention = _updater.NeedsAttention;
    }

    private string DescribeProgress(AppRelease release) => (_updater.Stage, _updater.Problem) switch
    {
        (UpdateStage.Downloading, _) =>
            $"Downloading: {_updater.DownloadProgress * release.InstallerSize / BytesPerMegabyte:0} of {release.InstallerSize / BytesPerMegabyte:0} MB",
        (UpdateStage.Installing, _) => "Click Yes when Windows asks for permission. Focus Loop then closes, updates and opens again.",
        (_, UpdateProblem.DownloadFailed) => "The download didn't work. Check that you're online, then try again.",
        (_, UpdateProblem.NotInstalled) => "It wasn't installed. When Windows asks for permission, click Yes.",
        _ => $"You have {_updater.CurrentVersion}. Updating keeps your settings and history.",
    };

    private string DescribeStatus()
    {
        if (!IsSupported)
            return StorePackage.IsPackaged
                ? "The Microsoft Store keeps this copy up to date."
                : "This copy can't update itself. Only one set up by the Windows installer can.";
        if (_updater.Stage == UpdateStage.Checking)
            return "Checking…";
        if (_updater.UpdatesOnClose)
            return $"{_updater.Release?.Version} will be installed when you close Focus Loop.";
        if (_updater.Problem == UpdateProblem.CheckFailed)
            return "Couldn't check for updates. Are you online?";
        if (_updater.Release is { } release)
            return $"{release.Version} is available.";
        return _updater.LastChecked is { } time
            ? $"You have the latest version. Checked {DescribeTime(time.LocalDateTime)}."
            : "Not checked yet.";
    }

    private static string DescribeTime(DateTime time) =>
        time.Date == DateTime.Today ? $"today at {time:t}" : $"{time:d MMMM} at {time:t}";
}
