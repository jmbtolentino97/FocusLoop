using System.Diagnostics;
using Avalonia.Threading;
using FocusLoop.Core;
using FocusLoop.Services;

namespace FocusLoop.ViewModels;

/// <summary>
/// The settings form. Every change takes effect at once through <see cref="Applied"/>. Saving to disk waits for a short
/// pause, so that holding down a stepper doesn't write the file many times a second.
/// </summary>
public sealed class SettingsViewModel : ObservableObject
{
    private static readonly TimeSpan SaveDelay = TimeSpan.FromMilliseconds(400);

    private readonly SettingsStore _store;
    private readonly AppSettings _original;
    private readonly DispatcherTimer _saveTimer;
    private readonly bool _isLoaded;
    private bool _hasUnsavedChanges;

    public SettingsViewModel(AppSettings current, SettingsStore store, UpdateViewModel updates, bool isTimerActive)
    {
        _store = store;
        _original = current;
        Updates = updates;
        IsTimerActive = isTimerActive;
        _saveTimer = new DispatcherTimer { Interval = SaveDelay };
        _saveTimer.Tick += (_, _) => Save();

        var timer = current.Timer;
        FocusSeconds = Seconds(timer.WorkDuration);
        ShortBreakSeconds = Seconds(timer.ShortBreakDuration);
        LongBreakSeconds = Seconds(timer.LongBreakDuration);
        SessionsBeforeLongBreak = timer.SessionsBeforeLongBreak;
        AutoStartWork = timer.AutoStartWork;
        AutoStartBreak = timer.AutoStartBreak;
        ShowWindowOnBreak = current.ShowWindowOnBreak;
        MiniTimerDuringFocus = current.MiniTimerDuringFocus;
        ReminderSeconds = Seconds(current.ReminderInterval);
        BreakNoticeSeconds = Seconds(current.BreakNoticeLead);
        FocusExtensionSeconds = Seconds(current.FocusExtension);
        CheckForUpdates = current.CheckForUpdates;
        Theme = current.Theme;
        Design = current.Design;
        _isLoaded = true;
    }

    /// <summary>Raised with the new settings as soon as anything changes.</summary>
    public event Action<AppSettings>? Applied;

    /// <summary>A session is under way, so it keeps its length and changed durations apply from the next one.</summary>
    public bool IsTimerActive { get; }

    public UpdateViewModel Updates { get; }

    public long MaxSessions => TimerSettings.MaxSessionsBeforeLongBreak;
    public long MinSessions => TimerSettings.MinSessionsBeforeLongBreak;

    public long FocusSeconds { get; set => Change(ref field, value); }
    public long ShortBreakSeconds { get; set => Change(ref field, value); }
    public long LongBreakSeconds { get; set => Change(ref field, value); }
    public long SessionsBeforeLongBreak { get; set => Change(ref field, value); }
    public bool AutoStartWork { get; set => Change(ref field, value); }
    public bool AutoStartBreak { get; set => Change(ref field, value); }
    public bool ShowWindowOnBreak { get; set => Change(ref field, value); }
    public bool MiniTimerDuringFocus { get; set => Change(ref field, value); }
    public long ReminderSeconds { get; set => Change(ref field, value); }
    public long BreakNoticeSeconds { get; set => Change(ref field, value); }
    public long FocusExtensionSeconds { get; set => Change(ref field, value); }
    public bool CheckForUpdates { get; set => Change(ref field, value); }
    public AppTheme Theme { get; set => Change(ref field, value); }
    public AppDesign Design { get; set => Change(ref field, value); }

    public string? ErrorMessage { get; private set => SetProperty(ref field, value); }

    /// <summary>Writes any change still waiting for its pause. Call when the form closes.</summary>
    public void Flush()
    {
        if (_hasUnsavedChanges)
            Save();
    }

    private void Change<T>(ref T field, T value, [System.Runtime.CompilerServices.CallerMemberName] string? name = null)
    {
        if (!SetProperty(ref field, value, name) || !_isLoaded)
            return;

        _hasUnsavedChanges = true;
        _saveTimer.Stop();
        _saveTimer.Start();
        Applied?.Invoke(Build());
    }

    private void Save()
    {
        _saveTimer.Stop();
        _hasUnsavedChanges = false;
        try
        {
            _store.Save(Build());
            ErrorMessage = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Trace.TraceError($"Could not save settings to '{_store.FilePath}': {ex}");
            ErrorMessage = $"Could not save settings: {ex.Message}";
        }
    }

    private AppSettings Build() => _original with
    {
        Timer = _original.Timer with
        {
            WorkDuration = TimeSpan.FromSeconds(FocusSeconds),
            ShortBreakDuration = TimeSpan.FromSeconds(ShortBreakSeconds),
            LongBreakDuration = TimeSpan.FromSeconds(LongBreakSeconds),
            SessionsBeforeLongBreak = (int)SessionsBeforeLongBreak,
            AutoStartWork = AutoStartWork,
            AutoStartBreak = AutoStartBreak,
        },
        ShowWindowOnBreak = ShowWindowOnBreak,
        MiniTimerDuringFocus = MiniTimerDuringFocus,
        ReminderInterval = TimeSpan.FromSeconds(ReminderSeconds),
        BreakNoticeLead = TimeSpan.FromSeconds(BreakNoticeSeconds),
        FocusExtension = TimeSpan.FromSeconds(FocusExtensionSeconds),
        CheckForUpdates = CheckForUpdates,
        Theme = Theme,
        Design = Design,
    };

    private static long Seconds(TimeSpan duration) => (long)duration.TotalSeconds;
}
