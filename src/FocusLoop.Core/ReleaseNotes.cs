using System.Text.RegularExpressions;

namespace FocusLoop.Core;

/// <summary>Turns release notes, which GitHub stores as Markdown, into plain text for the app to show.</summary>
public static partial class ReleaseNotes
{
    /// <summary>Covers what short release notes use: headings, bullets, links, bold and code. Anything else stays as written.</summary>
    public static string ToPlainText(string? markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
            return "";

        var lines = markdown.ReplaceLineEndings("\n").Split('\n').Select(ToPlainLine);
        return BlankLines().Replace(string.Join('\n', lines), "\n\n").Trim();
    }

    private static string ToPlainLine(string line)
    {
        line = Heading().Replace(line.TrimEnd(), "");
        line = Bullet().Replace(line, "$1•  ");
        line = Link().Replace(line, "$1");
        return Emphasis().Replace(line, "$2");
    }

    [GeneratedRegex(@"^#{1,6}\s+")]
    private static partial Regex Heading();

    [GeneratedRegex(@"^(\s*)[-*+]\s+")]
    private static partial Regex Bullet();

    [GeneratedRegex(@"!?\[([^\]]*)\]\([^)]*\)")]
    private static partial Regex Link();

    [GeneratedRegex(@"(\*\*|__|`)(.+?)\1")]
    private static partial Regex Emphasis();

    [GeneratedRegex(@"\n{3,}")]
    private static partial Regex BlankLines();
}
