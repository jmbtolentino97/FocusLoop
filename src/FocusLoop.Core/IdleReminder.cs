namespace FocusLoop.Core;

/// <summary>
/// Decides when to remind the user that the timer isn't running. Every full interval spent not running raises
/// <see cref="Due"/>. When that happens <see cref="IsActive"/> becomes true, and stays true until the timer runs again
/// or the user dismisses the reminder, in which case the next one comes a full interval later. A user who is looking at
/// the timer hasn't forgotten it, and neither has one who is away from the computer, so nothing is due during either (see
/// <see cref="SetUserIsLooking"/> and <see cref="SetUserIsAway"/>).
/// Like <see cref="PomodoroTimer"/> it owns no threads: the caller invokes <see cref="Tick"/>, and a clock set
/// backwards is ignored.
/// </summary>
public sealed class IdleReminder
{
    private readonly TimeProvider _time;
    private DateTimeOffset _lastTick;
    private TimeSpan _nextDueAt;
    private bool _isTimerRunning;
    private bool _isUserLooking;
    private bool _isUserAway;

    /// <summary>Starts out counting, because a timer that has just been created isn't running.</summary>
    public IdleReminder(TimeSpan interval, TimeProvider? time = null)
    {
        ValidateInterval(interval);
        _time = time ?? TimeProvider.System;
        _lastTick = _time.GetUtcNow();
        Interval = interval;
        _nextDueAt = interval;
    }

    public event EventHandler? Due;

    public TimeSpan Interval { get; private set; }

    /// <summary>The time since the timer last stopped running.</summary>
    public TimeSpan IdleTime { get; private set; }

    /// <summary>True from a reminder until the timer runs again or the user dismisses it.</summary>
    public bool IsActive { get; private set; }

    /// <summary>Reports whether the timer is running. Only a change between the two states restarts anything.</summary>
    public void SetTimerRunning(bool isRunning)
    {
        if (isRunning == _isTimerRunning)
            return;

        _isTimerRunning = isRunning;
        _lastTick = _time.GetUtcNow();
        IdleTime = TimeSpan.Zero;
        _nextDueAt = Interval;
        IsActive = false;
    }

    /// <summary>
    /// Reports whether the user is looking at the timer. While they are, no reminder is active or due. Once they look
    /// away, the next one comes a full interval later, so that simply switching windows doesn't set one off.
    /// </summary>
    public void SetUserIsLooking(bool isLooking)
    {
        if (isLooking == _isUserLooking)
            return;

        Accumulate();
        _isUserLooking = isLooking;
        if (isLooking)
            IsActive = false;
        else
            _nextDueAt = IdleTime + Interval;
    }

    /// <summary>
    /// Reports whether the user is away from the computer. While they are, no reminder is active or due. Once they are
    /// back, the next one comes a full interval later, which gives them time to start the timer themselves.
    /// </summary>
    public void SetUserIsAway(bool isAway)
    {
        if (isAway == _isUserAway)
            return;

        Accumulate();
        _isUserAway = isAway;
        if (isAway)
            IsActive = false;
        else
            _nextDueAt = IdleTime + Interval;
    }

    /// <summary>The next reminder comes one new interval from now; one already showing stays.</summary>
    public void ChangeInterval(TimeSpan interval)
    {
        ValidateInterval(interval);
        Accumulate();
        Interval = interval;
        _nextDueAt = IdleTime + interval;
    }

    /// <summary>The user closed the reminder. The timer still isn't running, so another follows after a full interval.</summary>
    public void Dismiss()
    {
        if (!IsActive)
            return;
        Accumulate();
        IsActive = false;
        _nextDueAt = IdleTime + Interval;
    }

    public void Tick()
    {
        Accumulate();
        if (_isTimerRunning || _isUserLooking || _isUserAway || IdleTime < _nextDueAt)
            return;

        // After a long sleep, one reminder is enough: don't replay the ones that were missed.
        _nextDueAt = IdleTime + Interval;
        IsActive = true;
        Due?.Invoke(this, EventArgs.Empty);
    }

    private void Accumulate()
    {
        var now = _time.GetUtcNow();
        var elapsed = now - _lastTick;
        _lastTick = now;
        if (!_isTimerRunning && elapsed > TimeSpan.Zero)
            IdleTime += elapsed;
    }

    private static void ValidateInterval(TimeSpan interval)
    {
        if (!TimerSettings.IsValidDuration(interval))
            throw new ArgumentOutOfRangeException(nameof(interval), interval,
                $"Interval must be between {TimerSettings.MinDuration} and {TimerSettings.MaxDuration}.");
    }
}
