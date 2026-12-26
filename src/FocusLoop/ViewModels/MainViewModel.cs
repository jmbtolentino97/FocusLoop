using System.Diagnostics;
using Avalonia.Threading;
using FocusLoop.Core;
using FocusLoop.Notifications;
using FocusLoop.Services;

namespace FocusLoop.ViewModels;

/// <summary>One dot in the "sessions until long break" indicator.</summary>
public readonly record struct SessionDot(bool IsDone, bool IsCurrent);

public sealed class MainViewModel : ObservableObject
{
    // Sub-second so the display never visibly lags the real remaining time.
    private static readonly TimeSpan TickInterval = TimeSpan.FromMilliseconds(200);

    // Only needs to notice when a whole interval has passed, and runs for as long as the timer is stopped.
    private static readonly TimeSpan ReminderTickInterval = TimeSpan.FromSeconds(1);

    // Beyond this many sessions per cycle the dots no longer fit; only the text is shown.
    private const int MaxSessionDots = 8;

    private const int BreakNoticeSteps = 64;

    private readonly SettingsStore _store;
    private readonly ActivityLog _log;
    private readonly TimeProvider _time;
    private readonly INotifier _notifier;
    private readonly PomodoroTimer _timer;
    private readonly DispatcherTimer _ticker;
    private readonly IdleReminder _reminder;
    private readonly DispatcherTimer _reminderTicker;
    private readonly Func<bool> _isScreenLocked;
    private AppSettings _settings;

    public MainViewModel(SettingsStore store, ActivityLog log, INotifier notifier, AppUpdater updater, TimeProvider time,
        Func<bool> isScreenLocked)
    {
        _store = store;
        _log = log;
        _time = time;
        _notifier = notifier;
        _isScreenLocked = isScreenLocked;
        _settings = store.Load();

        Updates = new UpdateViewModel(updater) { ChecksAutomatically = _settings.CheckForUpdates };

        _timer = new PomodoroTimer(_settings.Timer, time);
        _timer.PhaseCompleted += OnPhaseCompleted;
        _timer.ActivityEnded += (_, entry) => _log.Append(entry);

        _ticker = new DispatcherTimer { Interval = TickInterval };
        _ticker.Tick += (_, _) => Update(_timer.Tick);

        _reminder = new IdleReminder(_settings.ReminderInterval, time);
        _reminder.Due += OnReminderDue;
        _reminderTicker = new DispatcherTimer { Interval = ReminderTickInterval };
        _reminderTicker.Tick += (_, _) => Update(TickReminder);

        PlayCommand = new RelayCommand(() => Update(_timer.Start));
        PauseCommand = new RelayCommand(() => Update(_timer.Pause));
        PlayPauseCommand = new RelayCommand(() => Update(_timer.RunState == RunState.Running ? _timer.Pause : _timer.Start));
        ResetCommand = new RelayCommand(() => Update(_timer.Reset));
        SkipCommand = new RelayCommand(() => Update(_timer.Phase.IsBreak() ? _timer.SkipBreak : _timer.SkipFocus));
        SkipFocusCommand = new RelayCommand(() => Update(_timer.SkipFocus));
        SkipBreakCommand = new RelayCommand(() => Update(_timer.SkipBreak));
        ExtendFocusCommand = new RelayCommand(() => Update(() => _timer.ExtendFocus(_settings.FocusExtension)));

        Refresh();
    }

    public UpdateViewModel Updates { get; }

    /// <summary>No phase is running or paused, so there is no session to disturb.</summary>
    public bool IsIdle { get; private set => SetProperty(ref field, value); }

    /// <summary>
    /// True while a break is running, when the user opted in to full-screen breaks. A break that is paused or not
    /// yet started leaves the computer usable, so the screen is only covered again once it runs.
    /// </summary>
    public bool IsBreakTakeover { get; private set => SetProperty(ref field, value); }

    /// <summary>A focus session is running and the user wants the mini timer for those.</summary>
    public bool ShouldUseMiniTimer { get; private set => SetProperty(ref field, value); }

    /// <summary>Strength of the "break is near" notice, from 0 (none) to 1. Only a running focus session has one.</summary>
    public double BreakNoticeIntensity { get; private set => SetProperty(ref field, value); }
    public bool IsBreakNear { get; private set => SetProperty(ref field, value); }
    public bool IsLongBreakNext { get; private set => SetProperty(ref field, value); }
    public string BreakNoticeLabel { get; private set => SetProperty(ref field, value); } = "";
    public string ExtendFocusLabel { get; private set => SetProperty(ref field, value); } = "";

    /// <summary>True from a reminder until the timer runs, the user closes it, the main window gets focus, or the screen is locked.</summary>
    public bool IsReminderActive { get; private set => SetProperty(ref field, value); }
    public string ReminderTitle { get; private set => SetProperty(ref field, value); } = "";
    public string ReminderDetail { get; private set => SetProperty(ref field, value); } = "";

    /// <summary>Raised every reminder interval while the timer isn't running, to draw attention again.</summary>
    public event EventHandler? ReminderDue;

    /// <summary>Raised when a break is waiting to be started, when the user opted in to full-screen breaks.</summary>
    public event EventHandler? BreakWaiting;

    public RelayCommand PlayCommand { get; }
    public RelayCommand PauseCommand { get; }

    /// <summary>Pauses when running, otherwise starts or resumes (single-button controls).</summary>
    public RelayCommand PlayPauseCommand { get; }
    public RelayCommand ResetCommand { get; }

    /// <summary>Skips the current phase, whichever it is. Offer it only when <see cref="CanSkip"/>.</summary>
    public RelayCommand SkipCommand { get; }

    /// <summary>Skips the current phase if it's a focus session, and otherwise does nothing.</summary>
    public RelayCommand SkipFocusCommand { get; }

    /// <summary>Skips the current phase if it's a break, and otherwise does nothing.</summary>
    public RelayCommand SkipBreakCommand { get; }

    public RelayCommand ExtendFocusCommand { get; }

    public string RemainingText { get; private set => SetProperty(ref field, value); } = "";

    /// <summary>The mini timer's time: no ticking seconds while running, and exact otherwise, when nothing ticks anyway.</summary>
    public string GlanceText { get; private set => SetProperty(ref field, value); } = "";
    public double Progress { get; private set => SetProperty(ref field, value); }
    public double RemainingSeconds { get; private set => SetProperty(ref field, value); }
    public double PhaseSeconds { get; private set => SetProperty(ref field, value); }
    public string PhaseLabel { get; private set => SetProperty(ref field, value); } = "";
    public string StatusText { get; private set => SetProperty(ref field, value); } = "";
    public bool IsPaused { get; private set => SetProperty(ref field, value); }
    public bool IsFocusPhase { get; private set => SetProperty(ref field, value); }
    public bool IsShortBreak { get; private set => SetProperty(ref field, value); }
    public bool IsLongBreak { get; private set => SetProperty(ref field, value); }

    public string SessionText { get; private set => SetProperty(ref field, value); } = "";
    public IReadOnlyList<SessionDot> SessionDots { get; private set; } = [];

    public bool CanPlay { get; private set => SetProperty(ref field, value); }
    public string PlayLabel { get; private set => SetProperty(ref field, value); } = "";
    public bool CanPause { get; private set => SetProperty(ref field, value); }
    public bool CanReset { get; private set => SetProperty(ref field, value); }
    public bool CanSkip { get; private set => SetProperty(ref field, value); }

    /// <summary>
    /// Like <see cref="CanSkip"/>, but also true while a focus session is running. A button sits right by Pause, where
    /// one stray click would end the session; opening a menu and choosing from it is deliberate enough.
    /// </summary>
    public bool CanSkipFromMenu { get; private set => SetProperty(ref field, value); }
    public string SkipTip { get; private set => SetProperty(ref field, value); } = "";

    /// <summary>The settings currently in effect.</summary>
    public AppSettings Settings => _settings;

    public StatisticsViewModel CreateStatisticsViewModel() => new(_log.Load(), _time.GetLocalNow());

    /// <summary>Records the phase in progress, so that time spent isn't lost when the app closes.</summary>
    public void RecordActivityInProgress() => _timer.InterruptActivity();

    public SettingsViewModel CreateSettingsViewModel() => new(_settings, _store, Updates, _timer.RunState != RunState.Idle);

    /// <summary>Reports whether the main window has the user's attention. If it does, there is nothing to remind them of.</summary>
    public void SetMainWindowFocused(bool isFocused) => Update(() => _reminder.SetUserIsLooking(isFocused));

    /// <summary>The user chose to close the reminder. If the timer still isn't running, another follows after a full interval.</summary>
    public void DismissReminder() => Update(_reminder.Dismiss);

    /// <summary>Applies settings changed in the settings dialog, which saves them itself.</summary>
    public void ApplySettings(AppSettings settings)
    {
        _settings = settings;
        Updates.ChecksAutomatically = settings.CheckForUpdates;
        if (settings.ReminderInterval != _reminder.Interval)
            _reminder.ChangeInterval(settings.ReminderInterval);
        Update(() => _timer.UpdateSettings(settings.Timer));
    }

    /// <summary>Persists a design chosen outside the settings dialog. The choice still applies if saving fails.</summary>
    public void SaveDesign(AppDesign design)
    {
        _settings = _settings with { Design = design };
        try
        {
            _store.Save(_settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Trace.TraceError($"Could not save settings to '{_store.FilePath}': {ex}");
        }
    }

    private void Update(Action action)
    {
        action();
        Refresh();
    }

    private void Refresh()
    {
        var phase = _timer.Phase;
        var runState = _timer.RunState;
        var isBreak = phase.IsBreak();

        RemainingText = DurationFormat.Format(_timer.Remaining);
        GlanceText = runState == RunState.Running ? DurationFormat.FormatCalm(_timer.Remaining) : RemainingText;
        Progress = _timer.Progress;
        RemainingSeconds = _timer.Remaining.TotalSeconds;
        PhaseSeconds = _timer.PhaseDuration.TotalSeconds;
        PhaseLabel = phase.DisplayName();
        IsFocusPhase = phase == Phase.Work;
        IsShortBreak = phase == Phase.ShortBreak;
        IsLongBreak = phase == Phase.LongBreak;
        IsPaused = runState == RunState.Paused;
        IsIdle = runState == RunState.Idle;
        StatusText = runState switch
        {
            RunState.Paused => "Paused",
            RunState.Running => isBreak ? "Take a breather" : "Stay focused",
            _ => "Ready",
        };

        // Any running phase can be paused. A paused focus session can be reset or skipped; a break can always be skipped.
        CanPlay = runState != RunState.Running;
        PlayLabel = runState == RunState.Paused ? "Resume" : isBreak ? "Start break" : "Start focus";
        CanPause = runState == RunState.Running;
        CanReset = !isBreak && runState == RunState.Paused;
        CanSkip = isBreak || runState == RunState.Paused;
        CanSkipFromMenu = isBreak || runState != RunState.Idle;
        SkipTip = isBreak ? "Skip break" : "Skip focus session";

        // Before the takeover ends, so that a focus session auto-starting straight after a full-screen break goes directly
        // to the mini timer, without the main window appearing in between.
        ShouldUseMiniTimer = phase == Phase.Work && runState == RunState.Running && _settings.MiniTimerDuringFocus;
        IsBreakTakeover = isBreak && runState == RunState.Running && _settings.ShowWindowOnBreak;

        RefreshSessions(isBreak);
        RefreshReminder(phase, runState);
        RefreshBreakNotice(phase, runState);

        _ticker.IsEnabled = runState == RunState.Running;
    }

    private void RefreshBreakNotice(Phase phase, RunState runState)
    {
        var intensity = phase == Phase.Work && runState == RunState.Running
            ? BreakNotice.Intensity(_timer.Remaining, _timer.PhaseDuration, _settings.BreakNoticeLead)
            : 0;

        // Steps too small to see, so that the full-screen notice only repaints when it has visibly changed.
        BreakNoticeIntensity = Math.Round(intensity * BreakNoticeSteps) / BreakNoticeSteps;
        IsBreakNear = intensity > 0;

        var perCycle = _timer.Settings.SessionsBeforeLongBreak;
        IsLongBreakNext = (_timer.CompletedWorkSessions + 1) % perCycle == 0;
        BreakNoticeLabel = IsLongBreakNext ? "Long break soon" : "Short break soon";
        ExtendFocusLabel = FormatExtension(_settings.FocusExtension);
    }

    private static string FormatExtension(TimeSpan extension) => extension switch
    {
        { TotalSeconds: < 60 } => $"+{(int)extension.TotalSeconds} sec",
        { Seconds: 0 } => $"+{(int)extension.TotalMinutes} min",
        _ => $"+{DurationFormat.Format(extension)}",
    };

    private void RefreshReminder(Phase phase, RunState runState)
    {
        var isRunning = runState == RunState.Running;
        _reminder.SetTimerRunning(isRunning);
        _reminderTicker.IsEnabled = !isRunning;

        ReminderTitle = runState == RunState.Paused
            ? $"{phase.DisplayName()} is paused"
            : $"{phase.DisplayName()} hasn't started";
        var minutes = (int)_reminder.IdleTime.TotalMinutes;
        ReminderDetail = minutes switch
        {
            < 1 => "The timer isn't running.",
            1 => "The timer hasn't been running for 1 minute.",
            _ => $"The timer hasn't been running for {minutes} minutes.",
        };
        IsReminderActive = _reminder.IsActive;
    }

    private void TickReminder()
    {
        // Someone who locked the screen left on purpose, and couldn't start the timer from there anyway.
        _reminder.SetUserIsAway(_isScreenLocked());
        _reminder.Tick();
    }

    private void OnReminderDue(object? sender, EventArgs e)
    {
        RefreshReminder(_timer.Phase, _timer.RunState);
        _notifier.Show(ReminderTitle, ReminderDetail);
        ReminderDue?.Invoke(this, EventArgs.Empty);
    }

    private void RefreshSessions(bool isBreak)
    {
        var perCycle = _timer.Settings.SessionsBeforeLongBreak;
        var completed = _timer.CompletedWorkSessions;

        // During a break, the session that just finished is still the "current" one.
        var done = isBreak ? (completed - 1) % perCycle + 1 : completed % perCycle;
        var current = isBreak ? done : done + 1;

        SessionText = $"Session {current} of {perCycle}";

        var dots = perCycle > MaxSessionDots
            ? []
            : Enumerable.Range(1, perCycle).Select(i => new SessionDot(i <= done, i == current)).ToArray();
        if (!dots.SequenceEqual(SessionDots))
        {
            SessionDots = dots;
            OnPropertyChanged(nameof(SessionDots));
        }
    }

    private void OnPhaseCompleted(object? sender, PhaseCompletedEventArgs e)
    {
        var title = e.Next switch
        {
            Phase.ShortBreak => "Time for a short break",
            Phase.LongBreak => "Time for a long break",
            _ => "Time to focus",
        };
        var message = _timer.RunState == RunState.Running ? "The timer has started." : "Press start when you're ready.";
        _notifier.Show(title, message);

        // A running break covers the screen (see IsBreakTakeover). One that isn't running yet mustn't go unnoticed either.
        if (e.Next.IsBreak() && _timer.RunState != RunState.Running && _settings.ShowWindowOnBreak)
            BreakWaiting?.Invoke(this, EventArgs.Empty);
    }
}
