using System.Diagnostics;
using Avalonia.Threading;

namespace FocusLoop.Controls;

/// <summary>
/// A gauge value that moves smoothly. A refill (a new phase starting) sweeps across the gauge. Countdown ticks glide
/// when a single tick would be a visible jump, as in very short phases, and otherwise apply directly so that long
/// phases cost no extra frames.
/// </summary>
internal sealed class EasedValue(Action invalidate)
{
    // Below this a tick moves the gauge by less than a pixel or so: not worth animating.
    private const double GlideThreshold = 0.002;
    private static readonly TimeSpan SweepDuration = TimeSpan.FromMilliseconds(550);

    // Matches the view model's tick interval, so one glide ends as the next tick arrives.
    private static readonly TimeSpan GlideDuration = TimeSpan.FromMilliseconds(200);

    private readonly Stopwatch _clock = new();
    private DispatcherTimer? _timer;
    private TimeSpan _duration;
    private bool _isSweeping;
    private double _from;
    private double _to;

    public double Value { get; private set; }

    public void Set(double target, bool animate, bool isRefill)
    {
        _to = target;
        if (!animate)
        {
            _timer?.Stop();
            Value = target;
        }
        else if (isRefill)
        {
            Begin(SweepDuration, sweeping: true);
        }
        else if (_timer is { IsEnabled: true } && _isSweeping)
        {
            // A sweep in progress simply ends at the new target.
        }
        else if (Math.Abs(target - Value) >= GlideThreshold)
        {
            Begin(GlideDuration, sweeping: false);
        }
        else
        {
            _timer?.Stop();
            Value = target;
        }
    }

    private void Begin(TimeSpan duration, bool sweeping)
    {
        _from = Value;
        _duration = duration;
        _isSweeping = sweeping;
        _clock.Restart();
        _timer ??= CreateTimer();
        _timer.Start();
    }

    private DispatcherTimer CreateTimer()
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        timer.Tick += (_, _) =>
        {
            var t = Math.Min(1, _clock.Elapsed / _duration);
            // Sweeps settle with an ease-out; glides stay linear so the hand moves at a constant speed.
            var progress = _isSweeping ? 1 - Math.Pow(1 - t, 3) : t;
            Value = _from + (_to - _from) * progress;
            if (t >= 1)
                timer.Stop();
            invalidate();
        };
        return timer;
    }
}
