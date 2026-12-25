namespace FocusLoop.Notifications;

/// <summary>Shows a desktop notification. Implementations must never throw.</summary>
public interface INotifier
{
    void Show(string title, string message);
}

public static class Notifier
{
    public static INotifier CreateDefault() =>
#if WINDOWS
        new WindowsToastNotifier();
#else
        new NullNotifier();
#endif
}

/// <summary>Used on platforms without a notification implementation.</summary>
public sealed class NullNotifier : INotifier
{
    public void Show(string title, string message) { }
}
