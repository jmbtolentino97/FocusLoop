using System.Runtime.InteropServices;
using Avalonia.Controls;

namespace FocusLoop.Services;

/// <summary>Puts an always-on-top window back above everything else, including other always-on-top windows.</summary>
public static class AlwaysOnTop
{
    /// <summary>
    /// Avalonia's only way to do this is to switch <see cref="WindowBase.Topmost"/> off and on. On Windows, switching it
    /// off also switches it off for every window with the same owner, and Avalonia gives all windows that aren't in the
    /// taskbar one hidden owner. The other windows would then silently stop being on top, so there it's done directly.
    /// </summary>
    public static void Reassert(Window window)
    {
        if (OperatingSystem.IsWindows() && window.TryGetPlatformHandle() is { } handle)
        {
            const uint NoSize = 0x0001;
            const uint NoMove = 0x0002;
            const uint NoActivate = 0x0010;
            var topmost = new IntPtr(-1);

            window.Topmost = true;
            SetWindowPos(handle.Handle, topmost, 0, 0, 0, 0, NoSize | NoMove | NoActivate);
            return;
        }

        window.Topmost = false;
        window.Topmost = true;
    }

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int width, int height, uint flags);
}
