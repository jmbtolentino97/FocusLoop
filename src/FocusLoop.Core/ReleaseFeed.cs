using System.Net;
using System.Security.Cryptography;

namespace FocusLoop.Core;

/// <summary>Where new versions of the app are published.</summary>
public interface IReleaseFeed
{
    /// <summary>The newest published version, or null if there isn't one that can be installed.</summary>
    Task<AppRelease?> GetLatestAsync(CancellationToken cancellation = default);

    /// <summary>Downloads a release's installer. The file appears at <paramref name="path"/> only once it's complete and its fingerprint matches.</summary>
    /// <param name="onProgress">Called with the part received so far, from 0 to 1.</param>
    /// <exception cref="InvalidDataException">What arrived isn't the installer that was published.</exception>
    Task DownloadInstallerAsync(AppRelease release, string path, Action<double> onProgress, CancellationToken cancellation = default);
}

/// <summary>Reads the project's releases on GitHub. They're public, so this needs no account.</summary>
/// <param name="latestRelease">GitHub's address for the newest release that isn't a draft or a preview.</param>
public sealed class GitHubReleaseFeed(HttpClient http, Uri latestRelease) : IReleaseFeed
{
    private const int BufferSize = 81920;

    /// <summary>A download has no overall time limit, since that depends on the connection, but one that goes silent has failed.</summary>
    private static readonly TimeSpan SilenceLimit = TimeSpan.FromSeconds(30);

    public async Task<AppRelease?> GetLatestAsync(CancellationToken cancellation = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, latestRelease);
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var response = await http.SendAsync(request, cancellation);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null; // Nothing has been published yet.

        response.EnsureSuccessStatusCode();
        return AppRelease.Parse(await response.Content.ReadAsStringAsync(cancellation));
    }

    public async Task DownloadInstallerAsync(AppRelease release, string path, Action<double> onProgress, CancellationToken cancellation = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var partialPath = path + ".part";
        using var silence = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        silence.CancelAfter(SilenceLimit);
        try
        {
            using var response = await http.GetAsync(release.Installer, HttpCompletionOption.ResponseHeadersRead, silence.Token);
            response.EnsureSuccessStatusCode();
            await using (var source = await response.Content.ReadAsStreamAsync(silence.Token))
            await using (var file = File.Create(partialPath))
            {
                await CopyCheckedAsync(source, file, release, onProgress, silence);
            }
            File.Move(partialPath, path, overwrite: true);
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            throw new TimeoutException("The download stopped responding.");
        }
        finally
        {
            File.Delete(partialPath); // Already moved if all went well, which is fine: deleting a missing file does nothing.
        }
    }

    private static async Task CopyCheckedAsync(
        Stream source, Stream file, AppRelease release, Action<double> onProgress, CancellationTokenSource silence)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[BufferSize];
        long received = 0;
        int count;
        while ((count = await source.ReadAsync(buffer, silence.Token)) > 0)
        {
            silence.CancelAfter(SilenceLimit);
            received += count;
            if (received > release.InstallerSize)
                break; // Already wrong, so don't let it fill the disk.
            hash.AppendData(buffer, 0, count);
            await file.WriteAsync(buffer.AsMemory(0, count), silence.Token);
            onProgress((double)received / release.InstallerSize);
        }

        if (received != release.InstallerSize
            || !Convert.ToHexString(hash.GetHashAndReset()).Equals(release.InstallerSha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"The download of {release.InstallerFileName} isn't the file that was published.");
    }
}
