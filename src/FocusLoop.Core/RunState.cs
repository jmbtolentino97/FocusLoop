namespace FocusLoop.Core;

public enum RunState
{
    /// <summary>The current phase has not been started; the full duration remains.</summary>
    Idle,
    Running,
    Paused,
}
