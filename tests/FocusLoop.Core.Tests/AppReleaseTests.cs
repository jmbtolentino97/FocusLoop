using System.Text.Json;
using System.Text.Json.Nodes;
using FocusLoop.Core;

namespace FocusLoop.Core.Tests;

public class AppReleaseTests
{
    private const string Sha256 = "8a5a6711c3766a6e5fb74f280ba0e3551e719ce94538d901fdbd1f8f9920b3f0";

    /// <summary>The parts of GitHub's answer that matter, in the shape it really has.</summary>
    private static JsonObject GitHubRelease() => new()
    {
        ["html_url"] = "https://github.com/someone/FocusLoop/releases/tag/v1.2.0",
        ["tag_name"] = "v1.2.0",
        ["name"] = "Focus Loop 1.2.0",
        ["draft"] = false,
        ["prerelease"] = false,
        ["assets"] = new JsonArray
        {
            new JsonObject { ["name"] = "checksums.txt", ["size"] = 12, ["digest"] = null, ["browser_download_url"] = "https://github.com/x/checksums.txt" },
            new JsonObject
            {
                ["name"] = "FocusLoop-Setup-1.2.0.exe",
                ["size"] = 49744794,
                ["digest"] = $"sha256:{Sha256}",
                ["browser_download_url"] = "https://github.com/someone/FocusLoop/releases/download/v1.2.0/FocusLoop-Setup-1.2.0.exe",
            },
        },
        ["body"] = "- **Faster** start",
    };

    private static AppRelease? ParseWith(Action<JsonObject> change)
    {
        var release = GitHubRelease();
        change(release);
        return AppRelease.Parse(release.ToJsonString());
    }

    private static JsonNode Installer(JsonObject release) => release["assets"]![1]!;

    [Fact]
    public void Reads_a_release_with_its_installer()
    {
        var release = AppRelease.Parse(GitHubRelease().ToJsonString());

        Assert.NotNull(release);
        Assert.Equal(new Version(1, 2, 0), release.Version);
        Assert.Equal("•  Faster start", release.Notes);
        Assert.Equal("https://github.com/someone/FocusLoop/releases/tag/v1.2.0", release.Page.AbsoluteUri);
        Assert.Equal("https://github.com/someone/FocusLoop/releases/download/v1.2.0/FocusLoop-Setup-1.2.0.exe", release.Installer.AbsoluteUri);
        Assert.Equal(49744794, release.InstallerSize);
        Assert.Equal(Sha256, release.InstallerSha256);
        Assert.Equal("FocusLoop-Setup-1.2.0.exe", release.InstallerFileName);
    }

    [Fact]
    public void Accepts_a_tag_without_the_v()
    {
        Assert.Equal(new Version(1, 2, 0), ParseWith(r => r["tag_name"] = "1.2.0")?.Version);
    }

    [Theory]
    [InlineData("latest")]
    [InlineData("v1.2")]
    [InlineData("v1.2.0.1")]
    [InlineData("v1.2.0-beta")]
    [InlineData("vv1.2.0")]
    [InlineData("")]
    public void Ignores_a_tag_that_is_not_a_plain_version(string tag)
    {
        Assert.Null(ParseWith(r => r["tag_name"] = tag));
    }

    [Fact]
    public void Ignores_a_release_whose_installer_is_for_another_version()
    {
        Assert.Null(ParseWith(r => Installer(r)["name"] = "FocusLoop-Setup-1.1.0.exe"));
    }

    [Fact]
    public void Ignores_a_release_without_files()
    {
        Assert.Null(ParseWith(r => r["assets"] = new JsonArray()));
        Assert.Null(ParseWith(r => r.Remove("assets")));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("sha256:")]
    [InlineData("sha256:8a5a67")]
    [InlineData("sha512:" + Sha256)]
    [InlineData("sha256:" + "zz5a6711c3766a6e5fb74f280ba0e3551e719ce94538d901fdbd1f8f9920b3f0")]
    public void Ignores_an_installer_that_could_not_be_checked(string? digest)
    {
        Assert.Null(ParseWith(r => Installer(r)["digest"] = digest));
    }

    [Theory]
    [InlineData("http://github.com/FocusLoop-Setup-1.2.0.exe")]
    [InlineData("file:///C:/FocusLoop-Setup-1.2.0.exe")]
    [InlineData("ftp://localhost/FocusLoop-Setup-1.2.0.exe")]
    [InlineData("FocusLoop-Setup-1.2.0.exe")]
    public void Ignores_an_installer_at_an_unsafe_address(string url)
    {
        Assert.Null(ParseWith(r => Installer(r)["browser_download_url"] = url));
    }

    [Fact]
    public void Accepts_this_computer_as_the_source_for_trying_out_updates()
    {
        Assert.NotNull(ParseWith(r => Installer(r)["browser_download_url"] = "http://localhost:8080/FocusLoop-Setup-1.2.0.exe"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Ignores_an_installer_without_a_real_size(long size)
    {
        Assert.Null(ParseWith(r => Installer(r)["size"] = size));
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("\"text\"")]
    [InlineData("{}")]
    [InlineData("""{"tag_name":"v1.2.0","html_url":"https://github.com/x","assets":[1,null,"text"]}""")]
    public void Ignores_an_answer_in_an_unexpected_shape(string json)
    {
        Assert.Null(AppRelease.Parse(json));
    }

    [Fact]
    public void Rejects_an_answer_that_is_not_json()
    {
        Assert.ThrowsAny<JsonException>(() => AppRelease.Parse("<html>Sign in to the hotel Wi-Fi</html>"));
    }
}
