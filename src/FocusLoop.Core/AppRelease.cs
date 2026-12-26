using System.Text.Json;

namespace FocusLoop.Core;

/// <summary>A published version of the app, with the installer that updates to it.</summary>
/// <param name="Notes">What's new, as plain text.</param>
/// <param name="Page">The release's web page.</param>
/// <param name="InstallerSha256">The installer's fingerprint. A download that doesn't match it must never run.</param>
public sealed record AppRelease(Version Version, string Notes, Uri Page, Uri Installer, long InstallerSize, string InstallerSha256)
{
    public string InstallerFileName => FileNameFor(Version);

    /// <summary>
    /// Reads GitHub's description of a release. Returns null unless it's one the app can install: the tag is a version such
    /// as "v1.2.0", and there is an installer for that version whose download can be checked.
    /// </summary>
    /// <exception cref="JsonException">The text isn't JSON.</exception>
    public static AppRelease? Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var release = document.RootElement;
        if (ParseVersion(ReadText(release, "tag_name")) is not { } version
            || ParseUrl(ReadText(release, "html_url")) is not { } page
            || FindAsset(release, FileNameFor(version)) is not { } asset
            || ParseUrl(ReadText(asset, "browser_download_url")) is not { } installer
            || ReadSize(asset) is not { } size
            || ParseSha256(ReadText(asset, "digest")) is not { } sha256)
            return null;

        return new AppRelease(version, ReleaseNotes.ToPlainText(ReadText(release, "body")), page, installer, size, sha256);
    }

    // The name the installer script gives it (see installer/FocusLoop.iss).
    private static string FileNameFor(Version version) => $"FocusLoop-Setup-{version}.exe";

    private static Version? ParseVersion(string? tag)
    {
        var text = tag is ['v' or 'V', .. var rest] ? rest : tag;
        return Version.TryParse(text, out var version) && version is { Build: >= 0, Revision: < 0 } ? version : null;
    }

    /// <summary>Only encrypted addresses, or this computer itself, which is how updating is tried out without publishing anything.</summary>
    private static Uri? ParseUrl(string? text) =>
        Uri.TryCreate(text, UriKind.Absolute, out var url)
        && (url.Scheme == Uri.UriSchemeHttps || (url.Scheme == Uri.UriSchemeHttp && url.IsLoopback))
            ? url
            : null;

    private static string? ParseSha256(string? digest)
    {
        const string Prefix = "sha256:";
        return digest is not null
            && digest.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)
            && digest[Prefix.Length..] is { Length: 64 } hex
            && hex.All(char.IsAsciiHexDigit)
                ? hex
                : null;
    }

    private static JsonElement? FindAsset(JsonElement release, string fileName)
    {
        if (release.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
        {
            foreach (var asset in assets.EnumerateArray())
            {
                if (ReadText(asset, "name") == fileName)
                    return asset;
            }
        }
        return null;
    }

    private static string? ReadText(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static long? ReadSize(JsonElement asset) =>
        asset.TryGetProperty("size", out var value)
        && value.ValueKind == JsonValueKind.Number
        && value.TryGetInt64(out var size)
        && size > 0
            ? size
            : null;
}
