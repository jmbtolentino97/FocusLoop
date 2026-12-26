using System.Net;
using System.Security.Cryptography;
using FocusLoop.Core;

namespace FocusLoop.Core.Tests;

public sealed class ReleaseFeedTests : IDisposable
{
    private static readonly Uri Feed = new("https://api.example.com/latest");
    private static readonly byte[] Installer = [.. Enumerable.Range(0, 300_000).Select(i => (byte)(i * 7))];

    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"FocusLoopTests-{Guid.NewGuid():N}");
    private readonly List<double> _progress = [];

    private string InstallerPath => Path.Combine(_folder, "setup.exe");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    private sealed class FakeServer(Func<HttpRequestMessage, HttpContent?> respond, HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(status) { Content = respond(request) });
    }

    /// <summary>A connection that delivers a little and then nothing, until it's given up on.</summary>
    private sealed class SilentStream(CancellationTokenSource? cancelOnRead = null) : MemoryStream(new byte[10])
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (Position < Length)
                return await base.ReadAsync(buffer, cancellationToken);
            cancelOnRead?.Cancel();
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }
    }

    private static GitHubReleaseFeed FeedReturning(HttpContent? content, HttpStatusCode status = HttpStatusCode.OK) =>
        new(new HttpClient(new FakeServer(_ => content, status)), Feed);

    private static AppRelease ReleaseOf(byte[] installer) => new(
        new Version(1, 2, 0), "", new Uri("https://example.com"), new Uri("https://example.com/setup.exe"),
        installer.Length, Convert.ToHexStringLower(SHA256.HashData(installer)));

    [Fact]
    public async Task Reads_the_latest_release_from_the_feed()
    {
        Uri? asked = null;
        var json = $$"""
            {"tag_name":"v1.2.0","html_url":"https://example.com/r","assets":[{"name":"FocusLoop-Setup-1.2.0.exe","size":5,
            "digest":"sha256:{{new string('a', 64)}}","browser_download_url":"https://example.com/setup.exe"}]}
            """;
        var feed = new GitHubReleaseFeed(new HttpClient(new FakeServer(request => { asked = request.RequestUri; return new StringContent(json); })), Feed);

        var release = await feed.GetLatestAsync();

        Assert.Equal(Feed, asked);
        Assert.Equal(new Version(1, 2, 0), release?.Version);
    }

    [Fact]
    public async Task There_is_no_release_before_the_first_one_is_published()
    {
        Assert.Null(await FeedReturning(new StringContent("""{"message":"Not Found"}"""), HttpStatusCode.NotFound).GetLatestAsync());
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden)] // Also what GitHub answers when asked too often.
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task A_refused_request_is_an_error_and_not_an_absence_of_updates(HttpStatusCode status)
    {
        await Assert.ThrowsAsync<HttpRequestException>(() => FeedReturning(null, status).GetLatestAsync());
    }

    [Fact]
    public async Task Downloads_the_installer_and_reports_progress()
    {
        await FeedReturning(new ByteArrayContent(Installer)).DownloadInstallerAsync(ReleaseOf(Installer), InstallerPath, _progress.Add);

        Assert.Equal(Installer, await File.ReadAllBytesAsync(InstallerPath));
        Assert.Equal(1, _progress[^1]);
        Assert.Equal(_progress.Order(), _progress);
        Assert.Equal([InstallerPath], Directory.GetFiles(_folder));
    }

    [Fact]
    public async Task Replaces_an_older_download()
    {
        Directory.CreateDirectory(_folder);
        await File.WriteAllTextAsync(InstallerPath, "old");

        await FeedReturning(new ByteArrayContent(Installer)).DownloadInstallerAsync(ReleaseOf(Installer), InstallerPath, _progress.Add);

        Assert.Equal(Installer, await File.ReadAllBytesAsync(InstallerPath));
    }

    public static TheoryData<string, byte[]> WrongDownloads => new()
    {
        { "changed", [.. Installer[..^1], (byte)(Installer[^1] + 1)] },
        { "cut short", Installer[..^1] },
        { "too long", [.. Installer, 0] },
        { "empty", [] },
    };

    [Theory]
    [MemberData(nameof(WrongDownloads))]
    public async Task Refuses_and_removes_a_download_that_is_not_the_published_file(string problem, byte[] received)
    {
        var download = FeedReturning(new ByteArrayContent(received)).DownloadInstallerAsync(ReleaseOf(Installer), InstallerPath, _progress.Add);

        await Assert.ThrowsAsync<InvalidDataException>(() => download);
        Assert.True(Directory.GetFiles(_folder) is [], $"A download that was {problem} left a file behind.");
    }

    [Fact]
    public async Task Cancelling_stops_the_download_and_leaves_nothing_behind()
    {
        using var cancellation = new CancellationTokenSource();
        var feed = FeedReturning(new StreamContent(new SilentStream(cancelOnRead: cancellation)));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => feed.DownloadInstallerAsync(ReleaseOf(Installer), InstallerPath, _progress.Add, cancellation.Token));

        Assert.Empty(Directory.GetFiles(_folder));
    }
}
