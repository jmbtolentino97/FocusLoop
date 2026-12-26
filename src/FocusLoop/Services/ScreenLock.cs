using System.Runtime.InteropServices;

namespace FocusLoop.Services;

/// <summary>Tells whether the user's session is locked. Avalonia has no API for this.</summary>
public static class ScreenLock
{
    /// <summary>
    /// Asks Windows for the current state rather than listening for changes, so that a lock from before the app started,
    /// or one around sleep, can't be missed. Returns false when the state is unknown, and on other platforms.
    /// </summary>
    public static bool IsLocked()
    {
        if (!OperatingSystem.IsWindows())
            return false;

        const int CurrentSession = -1;
        const int SessionInfoEx = 25;
        const int Disconnected = 4; // Another user is signed in at the screen, or a remote session was left.
        const int Locked = 0;

        if (!WTSQuerySessionInformation(IntPtr.Zero, CurrentSession, SessionInfoEx, out var buffer, out var size))
            return false;
        try
        {
            if (size < Marshal.SizeOf<SessionInfo>())
                return false;
            var info = Marshal.PtrToStructure<SessionInfo>(buffer);
            return info.Level == 1 && (info.State == Disconnected || info.Flags == Locked);
        }
        finally
        {
            WTSFreeMemory(buffer);
        }
    }

    /// <summary>The start of WTSINFOEXW, up to the last field needed. Its level 1 data is aligned to 8 bytes.</summary>
    [StructLayout(LayoutKind.Explicit)]
    private struct SessionInfo
    {
        [FieldOffset(0)] public int Level;
        [FieldOffset(12)] public int State;
        [FieldOffset(16)] public int Flags;
    }

    [DllImport("wtsapi32.dll", EntryPoint = "WTSQuerySessionInformationW")]
    private static extern bool WTSQuerySessionInformation(IntPtr server, int sessionId, int infoClass, out IntPtr buffer, out int size);

    [DllImport("wtsapi32.dll")]
    private static extern void WTSFreeMemory(IntPtr memory);
}
