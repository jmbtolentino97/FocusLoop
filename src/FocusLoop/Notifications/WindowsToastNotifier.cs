#if WINDOWS
using System.Diagnostics;
using Microsoft.Toolkit.Uwp.Notifications;

namespace FocusLoop.Notifications;

/// <summary>
/// Windows toast notifications. The toolkit registers the unpackaged app with Windows automatically
/// (no Start-menu shortcut required).
/// </summary>
public sealed class WindowsToastNotifier : INotifier
{
    public void Show(string title, string message)
    {
        try
        {
            new ToastContentBuilder()
                .AddText(title)
                .AddText(message)
                .Show();
        }
        catch (Exception ex)
        {
            // Notifications are best-effort (e.g. disabled by policy or Focus Assist); never crash the timer.
            Trace.TraceWarning($"Could not show toast notification: {ex.Message}");
        }
    }
}
#endif
