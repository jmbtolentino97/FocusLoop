using System.Runtime.InteropServices;

namespace FocusLoop.Services;

/// <summary>Tells whether this copy runs from an MSIX package, as one installed from the Microsoft Store does.</summary>
public static class StorePackage
{
    /// <summary>
    /// True when Windows gives the running app a package identity. The Store then installs and updates the app, so it must not
    /// update itself. False on other platforms.
    /// </summary>
    public static bool IsPackaged { get; } = OperatingSystem.IsWindows() && HasPackageIdentity();

    private static bool HasPackageIdentity()
    {
        const int NoPackage = 15700; // APPMODEL_ERROR_NO_PACKAGE

        // Asks for the length only. A packaged app gets "buffer too small"; any other app gets NoPackage.
        var length = 0;
        return GetCurrentPackageFullName(ref length, IntPtr.Zero) != NoPackage;
    }

    [DllImport("kernel32.dll")]
    private static extern int GetCurrentPackageFullName(ref int packageFullNameLength, IntPtr packageFullName);
}
