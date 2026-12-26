using FocusLoop.Core;
using Microsoft.Extensions.Time.Testing;

namespace FocusLoop.Core.Tests;

public class PomodoroTimerTests
{
    private static readonly TimerSettings Short = new()
    {
        WorkDuration = TimeSpan.FromMinutes(10),
        ShortBreakDuration = TimeSpan.FromMinutes(2),
        LongBreakDuration = TimeSpan.FromMinutes(5),
        SessionsBeforeLongBreak = 2,
    };

    private readonly FakeTimeProvider _clock = new();
    private readonly List<PhaseCompletedEventArgs> _completions = [];

    private PomodoroTimer Create(TimerSettings? settings = null)
    {
        var timer = new PomodoroTimer(settings ?? Short, _clock);
        timer.PhaseCompleted += (_, e) => _completions.Add(e);
        return timer;
    }

    /// <summary>Advances the clock and ticks, like the UI's periodic timer would.</summary>
    private void Run(PomodoroTimer timer, TimeSpan duration)
    {
        _clock.Advance(duration);
        timer.Tick();
    }

    private void RunPhaseToEnd(PomodoroTimer timer)
    {
        timer.Start();
        Run(timer, timer.Remaining);
    }

    [Fact]
    public void NewTimer_IsIdleAtFullWorkDuration()
    {
        var timer = Create();
        Assert.Equal(Phase.Work, timer.Phase);
        Assert.Equal(RunState.Idle, timer.RunState);
        Assert.Equal(Short.WorkDuration, timer.Remaining);
        Assert.Equal(Short.WorkDuration, timer.PhaseDuration);
        Assert.Equal(0, timer.Progress);
        Assert.Equal(0, timer.CompletedWorkSessions);
    }

    [Fact]
    public void IdleTimer_DoesNotCountDown()
    {
        var timer = Create();
        Run(timer, TimeSpan.FromHours(1));
        Assert.Equal(Short.WorkDuration, timer.Remaining);
        Assert.Empty(_completions);
    }

    [Fact]
    public void RunningTimer_CountsDownFromDeadline()
    {
        var timer = Create();
        timer.Start();
        Run(timer, TimeSpan.FromMinutes(4) + TimeSpan.FromMilliseconds(500));
        Assert.Equal(TimeSpan.FromMinutes(6) - TimeSpan.FromMilliseconds(500), timer.Remaining);
        Assert.Equal(240.5 / 600, timer.Progress, precision: 6);
    }

    [Fact]
    public void Pause_FreezesRemainingTime_AndResumeContinues()
    {
        var timer = Create();
        timer.Start();
        Run(timer, TimeSpan.FromMinutes(3));
        timer.Pause();
        Assert.Equal(RunState.Paused, timer.RunState);

        Run(timer, TimeSpan.FromHours(2));
        Assert.Equal(TimeSpan.FromMinutes(7), timer.Remaining);

        timer.Start();
        Run(timer, TimeSpan.FromMinutes(2));
        Assert.Equal(TimeSpan.FromMinutes(5), timer.Remaining);
        Assert.Equal(RunState.Running, timer.RunState);
    }

    [Fact]
    public void Break_CanBePausedAndResumed()
    {
        var timer = Create(Short with { AutoStartBreak = true });
        RunPhaseToEnd(timer);
        Run(timer, TimeSpan.FromSeconds(30));

        timer.Pause();
        Assert.Equal(Phase.ShortBreak, timer.Phase);
        Assert.Equal(RunState.Paused, timer.RunState);

        Run(timer, TimeSpan.FromHours(1));
        Assert.Equal(TimeSpan.FromSeconds(90), timer.Remaining);
        Assert.Single(_completions); // only the work phase has completed

        timer.Start();
        Run(timer, TimeSpan.FromSeconds(90));
        Assert.Equal(Phase.Work, timer.Phase);
    }

    [Fact]
    public void StartWhileRunning_AndPauseWhenNotRunning_AreNoOps()
    {
        var timer = Create();
        timer.Pause();
        Assert.Equal(RunState.Idle, timer.RunState);

        timer.Start();
        Run(timer, TimeSpan.FromMinutes(1));
        timer.Start(); // must not restart the countdown
        Assert.Equal(TimeSpan.FromMinutes(9), timer.Remaining);

        timer.Pause();
        timer.Pause();
        Assert.Equal(TimeSpan.FromMinutes(9), timer.Remaining);
    }

    [Fact]
    public void Remaining_NeverNegative_BeforeTick()
    {
        var timer = Create();
        timer.Start();
        _clock.Advance(TimeSpan.FromHours(1));
        Assert.Equal(TimeSpan.Zero, timer.Remaining);
        Assert.Equal(1.0, timer.Progress);
    }

    [Fact]
    public void Tick_BeforeDeadline_DoesNotComplete()
    {
        var timer = Create();
        timer.Start();
        Run(timer, Short.WorkDuration - TimeSpan.FromTicks(1));
        Assert.Equal(Phase.Work, timer.Phase);
        Assert.Empty(_completions);
    }

    [Fact]
    public void CompletingWork_MovesToIdleShortBreak_WhenAutoStartBreakOff()
    {
        var timer = Create();
        RunPhaseToEnd(timer);

        Assert.Equal(Phase.ShortBreak, timer.Phase);
        Assert.Equal(RunState.Idle, timer.RunState);
        Assert.Equal(Short.ShortBreakDuration, timer.Remaining);
        Assert.Equal(1, timer.CompletedWorkSessions);
        var e = Assert.Single(_completions);
        Assert.Equal(Phase.Work, e.Completed);
        Assert.Equal(Phase.ShortBreak, e.Next);
    }

    [Fact]
    public void CompletingWork_StartsBreak_WhenAutoStartBreakOn()
    {
        var timer = Create(Short with { AutoStartBreak = true });
        RunPhaseToEnd(timer);
        Assert.Equal(Phase.ShortBreak, timer.Phase);
        Assert.Equal(RunState.Running, timer.RunState);

        Run(timer, TimeSpan.FromMinutes(1));
        Assert.Equal(TimeSpan.FromMinutes(1), timer.Remaining);
    }

    [Fact]
    public void CompletingBreak_MovesToWork_HonouringAutoStartWork()
    {
        var manual = Create();
        RunPhaseToEnd(manual);
        RunPhaseToEnd(manual);
        Assert.Equal(Phase.Work, manual.Phase);
        Assert.Equal(RunState.Idle, manual.RunState);

        var auto = Create(Short with { AutoStartWork = true });
        RunPhaseToEnd(auto);
        RunPhaseToEnd(auto);
        Assert.Equal(Phase.Work, auto.Phase);
        Assert.Equal(RunState.Running, auto.RunState);
    }

    [Fact]
    public void LongBreak_FollowsEveryNthWorkSession()
    {
        var timer = Create(Short with { SessionsBeforeLongBreak = 3 });
        var phases = new List<Phase>();
        for (var i = 0; i < 12; i++)
        {
            RunPhaseToEnd(timer);
            phases.Add(timer.Phase);
        }

        Phase[] expected =
        [
            Phase.ShortBreak, Phase.Work, Phase.ShortBreak, Phase.Work, Phase.LongBreak, Phase.Work,
            Phase.ShortBreak, Phase.Work, Phase.ShortBreak, Phase.Work, Phase.LongBreak, Phase.Work,
        ];
        Assert.Equal(expected, phases);
        Assert.Equal(6, timer.CompletedWorkSessions);
    }

    [Fact]
    public void SessionsBeforeLongBreakOfOne_AlwaysGivesLongBreak()
    {
        var timer = Create(Short with { SessionsBeforeLongBreak = 1 });
        RunPhaseToEnd(timer);
        Assert.Equal(Phase.LongBreak, timer.Phase);
    }

    [Fact]
    public void OversleptTime_IsNotCarriedIntoNextPhase()
    {
        var timer = Create(Short with { AutoStartBreak = true, AutoStartWork = true });
        timer.Start();
        Run(timer, TimeSpan.FromHours(5));

        Assert.Single(_completions);
        Assert.Equal(Phase.ShortBreak, timer.Phase);
        Assert.Equal(Short.ShortBreakDuration, timer.Remaining);
    }

    [Fact]
    public void Reset_RestoresFullDuration_WithoutCountingSession()
    {
        var timer = Create();
        timer.Start();
        Run(timer, TimeSpan.FromMinutes(9));
        timer.Reset();

        Assert.Equal(Phase.Work, timer.Phase);
        Assert.Equal(RunState.Idle, timer.RunState);
        Assert.Equal(Short.WorkDuration, timer.Remaining);
        Assert.Equal(0, timer.CompletedWorkSessions);
        Assert.Empty(_completions);
    }

    [Fact]
    public void SkipBreak_GoesToIdleWork_WithoutEvent()
    {
        var timer = Create(Short with { AutoStartBreak = true });
        RunPhaseToEnd(timer);
        _completions.Clear();

        timer.SkipBreak();
        Assert.Equal(Phase.Work, timer.Phase);
        Assert.Equal(RunState.Idle, timer.RunState);
        Assert.Equal(Short.WorkDuration, timer.Remaining);
        Assert.Empty(_completions);
    }

    [Fact]
    public void SkipBreak_DuringWork_IsNoOp()
    {
        var timer = Create();
        timer.Start();
        Run(timer, TimeSpan.FromMinutes(1));
        timer.SkipBreak();
        Assert.Equal(Phase.Work, timer.Phase);
        Assert.Equal(RunState.Running, timer.RunState);
        Assert.Equal(TimeSpan.FromMinutes(9), timer.Remaining);
    }

    [Fact]
    public void UpdateSettings_WhenIdle_AppliesNewDurationImmediately()
    {
        var timer = Create();
        timer.UpdateSettings(Short with { WorkDuration = TimeSpan.FromMinutes(50) });
        Assert.Equal(TimeSpan.FromMinutes(50), timer.Remaining);
        Assert.Equal(TimeSpan.FromMinutes(50), timer.PhaseDuration);
    }

    [Fact]
    public void UpdateSettings_WhenRunning_KeepsCurrentPhaseTiming()
    {
        var timer = Create();
        timer.Start();
        Run(timer, TimeSpan.FromMinutes(4));
        timer.UpdateSettings(Short with { WorkDuration = TimeSpan.FromMinutes(1), ShortBreakDuration = TimeSpan.FromMinutes(3) });

        Assert.Equal(RunState.Running, timer.RunState);
        Assert.Equal(TimeSpan.FromMinutes(6), timer.Remaining);
        Assert.Equal(TimeSpan.FromMinutes(10), timer.PhaseDuration);
        Assert.Equal(0.4, timer.Progress, precision: 6);

        Run(timer, TimeSpan.FromMinutes(6));
        Assert.Equal(Phase.ShortBreak, timer.Phase);
        Assert.Equal(TimeSpan.FromMinutes(3), timer.Remaining);
    }

    [Fact]
    public void PhaseCompletedHandler_SeesNewState()
    {
        var timer = new PomodoroTimer(Short, _clock);
        Phase? phaseSeen = null;
        timer.PhaseCompleted += (_, _) => phaseSeen = timer.Phase;
        RunPhaseToEnd(timer);
        Assert.Equal(Phase.ShortBreak, phaseSeen);
    }

    [Fact]
    public void ClockSetBackwards_NeitherAddsTimeNorFreezesCountdown()
    {
        var clock = new AdjustableClock();
        var timer = new PomodoroTimer(Short, clock);
        timer.Start();
        clock.Now += TimeSpan.FromMinutes(2);
        timer.Tick();

        clock.Now -= TimeSpan.FromHours(1);
        timer.Tick();
        Assert.Equal(TimeSpan.FromMinutes(8), timer.Remaining);

        clock.Now += TimeSpan.FromMinutes(1);
        timer.Tick();
        Assert.Equal(TimeSpan.FromMinutes(7), timer.Remaining);

        clock.Now -= TimeSpan.FromHours(1);
        timer.Pause();
        Assert.Equal(TimeSpan.FromMinutes(7), timer.Remaining);
    }

    /// <summary>Unlike FakeTimeProvider, allows moving the wall clock backwards.</summary>
    private sealed class AdjustableClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 1, 1, 9, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public void Extending_adds_time_to_the_running_focus_session()
    {
        var timer = Create();
        timer.Start();
        Run(timer, TimeSpan.FromMinutes(9));

        Assert.True(timer.ExtendFocus(TimeSpan.FromMinutes(5)));

        Assert.Equal(TimeSpan.FromMinutes(6), timer.Remaining);
        Assert.Equal(TimeSpan.FromMinutes(15), timer.PhaseDuration);
        Assert.Equal(RunState.Running, timer.RunState);
    }

    [Fact]
    public void Extended_session_ends_at_the_new_time()
    {
        var timer = Create();
        timer.Start();
        Run(timer, TimeSpan.FromMinutes(9));
        timer.ExtendFocus(TimeSpan.FromMinutes(5));

        Run(timer, TimeSpan.FromMinutes(6) - TimeSpan.FromSeconds(1));
        Assert.Equal(Phase.Work, timer.Phase);
        Assert.Empty(_completions);

        Run(timer, TimeSpan.FromSeconds(1));
        Assert.Equal(Phase.ShortBreak, timer.Phase);
        Assert.Single(_completions);
    }

    [Fact]
    public void Extensions_add_up()
    {
        var timer = Create();
        timer.Start();

        timer.ExtendFocus(TimeSpan.FromMinutes(5));
        timer.ExtendFocus(TimeSpan.FromMinutes(5));

        Assert.Equal(TimeSpan.FromMinutes(20), timer.Remaining);
    }

    [Fact]
    public void Extending_keeps_progress_consistent_with_the_longer_session()
    {
        var timer = Create();
        timer.Start();
        Run(timer, TimeSpan.FromMinutes(5));

        timer.ExtendFocus(TimeSpan.FromMinutes(10));

        Assert.Equal(0.25, timer.Progress, precision: 6);
    }

    [Fact]
    public void Only_the_extended_session_is_longer()
    {
        var timer = Create(Short with { AutoStartBreak = true, AutoStartWork = true });
        timer.Start();
        timer.ExtendFocus(TimeSpan.FromMinutes(5));
        Run(timer, TimeSpan.FromMinutes(15));
        Run(timer, Short.ShortBreakDuration);

        Assert.Equal(Phase.Work, timer.Phase);
        Assert.Equal(Short.WorkDuration, timer.PhaseDuration);
    }

    [Fact]
    public void Extending_does_not_count_as_a_completed_session()
    {
        var timer = Create();
        timer.Start();

        timer.ExtendFocus(TimeSpan.FromMinutes(5));

        Assert.Equal(0, timer.CompletedWorkSessions);
    }

    [Fact]
    public void Reset_after_extending_restores_the_configured_duration()
    {
        var timer = Create();
        timer.Start();
        timer.ExtendFocus(TimeSpan.FromMinutes(5));
        timer.Pause();

        timer.Reset();

        Assert.Equal(Short.WorkDuration, timer.PhaseDuration);
        Assert.Equal(Short.WorkDuration, timer.Remaining);
    }

    [Fact]
    public void Cannot_extend_an_idle_session()
    {
        var timer = Create();

        Assert.False(timer.ExtendFocus(TimeSpan.FromMinutes(5)));

        Assert.Equal(Short.WorkDuration, timer.Remaining);
    }

    [Fact]
    public void Cannot_extend_a_paused_session()
    {
        var timer = Create();
        timer.Start();
        Run(timer, TimeSpan.FromMinutes(1));
        timer.Pause();

        Assert.False(timer.ExtendFocus(TimeSpan.FromMinutes(5)));

        Assert.Equal(TimeSpan.FromMinutes(9), timer.Remaining);
    }

    [Fact]
    public void Cannot_extend_a_break()
    {
        var timer = Create(Short with { AutoStartBreak = true });
        timer.Start();
        Run(timer, Short.WorkDuration);
        Assert.Equal(RunState.Running, timer.RunState);

        Assert.False(timer.ExtendFocus(TimeSpan.FromMinutes(5)));

        Assert.Equal(Short.ShortBreakDuration, timer.Remaining);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Rejects_a_non_positive_extension(int minutes)
    {
        var timer = Create();
        timer.Start();

        Assert.Throws<ArgumentOutOfRangeException>(() => timer.ExtendFocus(TimeSpan.FromMinutes(minutes)));
    }

    [Fact]
    public void Skipping_a_paused_focus_session_moves_to_an_idle_break()
    {
        var timer = Create();
        timer.Start();
        Run(timer, TimeSpan.FromMinutes(1));
        timer.Pause();

        timer.SkipFocus();

        Assert.Equal(Phase.ShortBreak, timer.Phase);
        Assert.Equal(RunState.Idle, timer.RunState);
        Assert.Equal(Short.ShortBreakDuration, timer.Remaining);
    }

    [Fact]
    public void Skipped_focus_session_counts_towards_the_long_break()
    {
        var timer = Create();
        timer.Start();
        timer.Pause();
        timer.SkipFocus();
        timer.SkipBreak();

        timer.Start();
        timer.Pause();
        timer.SkipFocus();

        Assert.Equal(2, timer.CompletedWorkSessions);
        Assert.Equal(Phase.LongBreak, timer.Phase);
    }

    [Fact]
    public void Skipping_focus_does_not_raise_phase_completed()
    {
        var timer = Create();
        timer.Start();
        timer.Pause();

        timer.SkipFocus();

        Assert.Empty(_completions);
    }

    [Fact]
    public void Skipping_focus_starts_the_break_when_breaks_auto_start()
    {
        var timer = Create(Short with { AutoStartBreak = true });
        timer.Start();
        timer.Pause();

        timer.SkipFocus();

        Assert.Equal(Phase.ShortBreak, timer.Phase);
        Assert.Equal(RunState.Running, timer.RunState);
        Assert.Equal(Short.ShortBreakDuration, timer.Remaining);
    }

    [Fact]
    public void Skipping_focus_leaves_the_break_waiting_when_breaks_do_not_auto_start()
    {
        var timer = Create(Short with { AutoStartWork = true });
        timer.Start();
        timer.Pause();

        timer.SkipFocus();

        Assert.Equal(Phase.ShortBreak, timer.Phase);
        Assert.Equal(RunState.Idle, timer.RunState);
    }

    [Fact]
    public void Break_started_by_skipping_focus_counts_down_from_then()
    {
        var timer = Create(Short with { AutoStartBreak = true });
        timer.Start();
        timer.Pause();
        timer.SkipFocus();

        Run(timer, TimeSpan.FromSeconds(30));

        Assert.Equal(Short.ShortBreakDuration - TimeSpan.FromSeconds(30), timer.Remaining);
    }

    [Fact]
    public void Skipping_a_running_focus_session_moves_to_an_idle_break_and_counts_it()
    {
        var timer = Create();
        timer.Start();
        Run(timer, TimeSpan.FromMinutes(1));

        timer.SkipFocus();

        Assert.Equal(Phase.ShortBreak, timer.Phase);
        Assert.Equal(RunState.Idle, timer.RunState);
        Assert.Equal(Short.ShortBreakDuration, timer.Remaining);
        Assert.Equal(1, timer.CompletedWorkSessions);
        Assert.Empty(_completions);
    }

    [Fact]
    public void Break_started_by_skipping_a_running_focus_session_gets_its_full_length()
    {
        var timer = Create(Short with { AutoStartBreak = true });
        timer.Start();
        _clock.Advance(TimeSpan.FromMinutes(1)); // Not ticked: this minute mustn't be taken off the break instead.

        timer.SkipFocus();

        Assert.Equal(RunState.Running, timer.RunState);
        Assert.Equal(Short.ShortBreakDuration, timer.Remaining);
    }

    [Fact]
    public void Skip_focus_does_nothing_during_a_running_break()
    {
        var timer = Create(Short with { AutoStartBreak = true });
        timer.Start();
        Run(timer, Short.WorkDuration);

        timer.SkipFocus();

        Assert.Equal(Phase.ShortBreak, timer.Phase);
        Assert.Equal(RunState.Running, timer.RunState);
        Assert.Equal(1, timer.CompletedWorkSessions);
    }

    [Fact]
    public void Cannot_skip_an_idle_focus_session()
    {
        var timer = Create();

        timer.SkipFocus();

        Assert.Equal(Phase.Work, timer.Phase);
        Assert.Equal(0, timer.CompletedWorkSessions);
    }

    [Fact]
    public void Skip_focus_does_nothing_during_a_paused_break()
    {
        var timer = Create(Short with { AutoStartBreak = true });
        timer.Start();
        Run(timer, Short.WorkDuration);
        timer.Pause();

        timer.SkipFocus();

        Assert.Equal(Phase.ShortBreak, timer.Phase);
        Assert.Equal(RunState.Paused, timer.RunState);
        Assert.Equal(1, timer.CompletedWorkSessions);
    }

    [Fact]
    public void Skipping_a_break_starts_focus_when_focus_auto_starts()
    {
        var timer = Create(Short with { AutoStartBreak = true, AutoStartWork = true });
        timer.Start();
        Run(timer, Short.WorkDuration);
        Assert.Equal(Phase.ShortBreak, timer.Phase);

        timer.SkipBreak();

        Assert.Equal(Phase.Work, timer.Phase);
        Assert.Equal(RunState.Running, timer.RunState);
        Assert.Equal(Short.WorkDuration, timer.Remaining);
    }

    [Fact]
    public void Skipping_a_waiting_break_starts_focus_when_focus_auto_starts()
    {
        var timer = Create(Short with { AutoStartWork = true });
        timer.Start();
        Run(timer, Short.WorkDuration);
        Assert.Equal(RunState.Idle, timer.RunState);

        timer.SkipBreak();

        Assert.Equal(RunState.Running, timer.RunState);
    }

    [Fact]
    public void Skipping_a_break_leaves_focus_waiting_when_focus_does_not_auto_start()
    {
        var timer = Create(Short with { AutoStartBreak = true });
        timer.Start();
        Run(timer, Short.WorkDuration);

        timer.SkipBreak();

        Assert.Equal(Phase.Work, timer.Phase);
        Assert.Equal(RunState.Idle, timer.RunState);
    }

    [Fact]
    public void Auto_started_focus_after_a_skip_counts_down_from_then()
    {
        var timer = Create(Short with { AutoStartBreak = true, AutoStartWork = true });
        timer.Start();
        Run(timer, Short.WorkDuration);
        timer.SkipBreak();

        Run(timer, TimeSpan.FromMinutes(1));

        Assert.Equal(Short.WorkDuration - TimeSpan.FromMinutes(1), timer.Remaining);
    }
}
