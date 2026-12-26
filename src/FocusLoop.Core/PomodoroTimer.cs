namespace FocusLoop.Core;

public sealed class PhaseCompletedEventArgs(Phase completed, Phase next) : EventArgs
{
    public Phase Completed { get; } = completed;
    public Phase Next { get; } = next;
}

/// <summary>
/// Pomodoro state machine: Work → Short break → Work → … → Long break (every
/// <see cref="TimerSettings.SessionsBeforeLongBreak"/> completed work sessions).
/// </summary>
/// <remarks>
/// The timer owns no threads or OS timers. Elapsed time is accumulated from the <see cref="TimeProvider"/>
/// wall clock on every <see cref="Tick"/>, so it never drifts and keeps counting while the machine sleeps;
/// a clock set backwards is ignored (costing at most one tick interval) rather than freezing the countdown.
/// Phase completion happens only inside <see cref="Tick"/>, which the host calls periodically.
/// Not thread-safe: use from a single thread (the UI thread).
/// </remarks>
public sealed class PomodoroTimer
{
    private readonly TimeProvider _time;

    // Remaining time as of _lastSeen. While running, time since _lastSeen is still to be subtracted.
    private TimeSpan _remaining;
    private DateTimeOffset _lastSeen;

    // When the current phase first started; null until then.
    private DateTimeOffset? _startedAt;

    public PomodoroTimer(TimerSettings settings, TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        Settings = settings;
        _time = time ?? TimeProvider.System;
        EnterPhase(Phase.Work);
    }

    /// <summary>Raised from <see cref="Tick"/> when a phase runs out. Not raised for manual reset or skip.</summary>
    public event EventHandler<PhaseCompletedEventArgs>? PhaseCompleted;

    /// <summary>Raised when a phase that was started comes to an end, however that happened. For keeping a history.</summary>
    public event EventHandler<ActivityEntry>? ActivityEnded;

    public TimerSettings Settings { get; private set; }
    public Phase Phase { get; private set; }
    public RunState RunState { get; private set; }
    public int CompletedWorkSessions { get; private set; }

    /// <summary>Total length of the current phase, set when the phase was entered (or reset) and grown by <see cref="ExtendFocus"/>.</summary>
    public TimeSpan PhaseDuration { get; private set; }

    public TimeSpan Remaining
    {
        get
        {
            if (RunState != RunState.Running)
                return _remaining;
            return Subtract(_remaining, _time.GetUtcNow() - _lastSeen);
        }
    }

    /// <summary>Fraction of the current phase that has elapsed, in [0, 1].</summary>
    public double Progress => Math.Clamp(1.0 - Remaining / PhaseDuration, 0.0, 1.0);

    /// <summary>Starts the current phase, or resumes it if paused. No-op while running.</summary>
    public void Start()
    {
        if (RunState == RunState.Running)
            return;
        _lastSeen = _time.GetUtcNow();
        _startedAt ??= _time.GetLocalNow();
        RunState = RunState.Running;
    }

    /// <summary>Pauses the running phase, keeping its remaining time. No-op unless running.</summary>
    public void Pause()
    {
        if (RunState != RunState.Running)
            return;
        Advance();
        RunState = RunState.Paused;
    }

    /// <summary>Stops the current phase and restores its full duration.</summary>
    public void Reset()
    {
        EndActivity(ActivityOutcome.Interrupted);
        EnterPhase(Phase);
    }

    /// <summary>Records what has happened so far of the current phase, as when the app is closing. It won't be recorded twice.</summary>
    public void InterruptActivity() => EndActivity(ActivityOutcome.Interrupted);

    /// <summary>
    /// Ends the current break early and moves to the work phase, which starts by itself if the settings say focus sessions
    /// auto-start. No-op during work.
    /// </summary>
    public void SkipBreak()
    {
        if (!Phase.IsBreak())
            return;
        EndActivity(ActivityOutcome.Skipped);
        EnterPhase(Phase.Work);
        if (Settings.AutoStarts(Phase.Work))
            Start();
    }

    /// <summary>
    /// Ends a running or paused focus session early and moves to the next break, which starts by itself if the settings
    /// say breaks auto-start. The session counts as completed, so the cycle carries on as usual. No-op during a break, or if
    /// the focus session hasn't started.
    /// </summary>
    public void SkipFocus()
    {
        if (Phase != Phase.Work || RunState == RunState.Idle)
            return;
        EndActivity(ActivityOutcome.Skipped);
        CompletedWorkSessions++;
        EnterPhase(NextPhaseAfter(Phase.Work));
        if (Settings.AutoStarts(Phase))
            Start();
    }

    /// <summary>
    /// Adds time to the running focus session. Only this session gets longer: later ones use the configured duration.
    /// Returns false and changes nothing unless a focus session is running.
    /// </summary>
    public bool ExtendFocus(TimeSpan by)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(by, TimeSpan.Zero);
        if (Phase != Phase.Work || RunState != RunState.Running)
            return false;

        Advance();
        _remaining += by;
        PhaseDuration += by;
        return true;
    }

    /// <summary>
    /// Replaces the settings. An idle phase picks up its new duration immediately; a running or paused
    /// phase keeps its current timing, and the new durations apply from the next phase.
    /// </summary>
    public void UpdateSettings(TimerSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        Settings = settings;
        if (RunState == RunState.Idle)
            EnterPhase(Phase);
    }

    /// <summary>
    /// Completes the current phase if its time is up. Call periodically while running.
    /// Time beyond the end of a phase (e.g. after the machine slept) is discarded rather than carried
    /// into the next phase, so at most one phase completes per call.
    /// </summary>
    public void Tick()
    {
        if (RunState != RunState.Running)
            return;
        Advance();
        if (_remaining > TimeSpan.Zero)
            return;

        EndActivity(ActivityOutcome.Completed);

        var completed = Phase;
        if (completed == Phase.Work)
            CompletedWorkSessions++;

        var next = NextPhaseAfter(completed);
        EnterPhase(next);
        if (Settings.AutoStarts(next))
            Start();

        PhaseCompleted?.Invoke(this, new PhaseCompletedEventArgs(completed, next));
    }

    private Phase NextPhaseAfter(Phase completed)
    {
        if (completed.IsBreak())
            return Phase.Work;
        return CompletedWorkSessions % Settings.SessionsBeforeLongBreak == 0 ? Phase.LongBreak : Phase.ShortBreak;
    }

    private void EndActivity(ActivityOutcome outcome)
    {
        if (_startedAt is not { } startedAt)
            return;
        if (RunState == RunState.Running)
            Advance();

        _startedAt = null;
        var active = PhaseDuration - _remaining;
        if (active >= TimeSpan.FromSeconds(1)) // Less than that was a slip of the finger rather than activity.
            ActivityEnded?.Invoke(this, new ActivityEntry(Phase, startedAt, _time.GetLocalNow(), active, outcome));
    }

    private void EnterPhase(Phase phase)
    {
        _startedAt = null;
        Phase = phase;
        PhaseDuration = Settings.DurationOf(phase);
        _remaining = PhaseDuration;
        RunState = RunState.Idle;
    }

    /// <summary>Folds the time since the last observation into <see cref="_remaining"/>.</summary>
    private void Advance()
    {
        var now = _time.GetUtcNow();
        _remaining = Subtract(_remaining, now - _lastSeen);
        _lastSeen = now; // also re-anchors after the clock was set backwards
    }

    /// <summary>Subtracts elapsed time, ignoring negative spans (clock set back) and never going below zero.</summary>
    private static TimeSpan Subtract(TimeSpan remaining, TimeSpan elapsed) =>
        elapsed <= TimeSpan.Zero ? remaining
        : elapsed >= remaining ? TimeSpan.Zero
        : remaining - elapsed;
}
