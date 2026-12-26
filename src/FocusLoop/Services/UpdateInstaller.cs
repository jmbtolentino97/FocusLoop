using System.Diagnostics;
using System.Security.Cryptography;
using FocusLoop.Core;

namespace FocusLoop.Services;

/// <summary>Updates the app by running the same Windows installer that people first set it up with (see installer/FocusLoop.iss).</summary>
public sealed class UpdateInstaller : IUpdateInstaller
{
    private static readonly string DownloadFolder = Path.Combine(Path.GetTempPath(), "FocusLoop-Update");

    /// <summary>
    /// The installer leaves its uninstaller next to the app. A copy that was built or unpacked by hand doesn't have one. A copy
    /// from the Microsoft Store is updated by the Store instead.
    /// </summary>
    public bool IsSupported { get; } =
        OperatingSystem.IsWindows() && !StorePackage.IsPackaged && File.Exists(Path.Combine(AppContext.BaseDirectory, "unins000.exe"));

    public string PathFor(AppRelease release) => Path.Combine(DownloadFolder, release.InstallerFileName);

    public async Task RunAsync(AppRelease release, bool reopenApp)
    {
        // Stays open while the installer runs, so that nothing can swap the file between checking it and starting it.
        using var file = new FileStream(PathFor(release), FileMode.Open, FileAccess.Read, FileShare.Read);
        if (!Convert.ToHexString(SHA256.HashData(file)).Equals(release.InstallerSha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"{file.Name} has changed since it was downloaded.");

        // Silent only means no questions: a small progress window still shows. Windows asks for permission before that.
        using var installer = Process.Start(new ProcessStartInfo(file.Name)
        {
            Arguments = "/SILENT /SUPPRESSMSGBOXES /NORESTART" + (reopenApp ? " /REOPEN=1" : ""),
            UseShellExecute = true,
        });
        if (installer is not null)
            await installer.WaitForExitAsync();
    }

    /// <summary>Removes installers that have done their job. One that's still finishing up stays until next time.</summary>
    public static void RemoveDownloads()
    {
        try
        {
            if (Directory.Exists(DownloadFolder))
                Directory.Delete(DownloadFolder, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Trace.TraceInformation($"Could not remove old installers yet: {ex.Message}");
        }
    }
}
