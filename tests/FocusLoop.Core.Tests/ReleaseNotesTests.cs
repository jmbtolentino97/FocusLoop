using FocusLoop.Core;

namespace FocusLoop.Core.Tests;

public class ReleaseNotesTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \r\n ")]
    public void Missing_notes_are_empty(string? markdown)
    {
        Assert.Equal("", ReleaseNotes.ToPlainText(markdown));
    }

    [Theory]
    [InlineData("## What's new", "What's new")]
    [InlineData("- One\r\n- Two", "•  One\n•  Two")]
    [InlineData("* One\n  * Inner", "•  One\n  •  Inner")]
    [InlineData("The **mini timer** and `settings.json`", "The mini timer and settings.json")]
    [InlineData("See [the guide](https://example.com/a) first", "See the guide first")]
    [InlineData("One\n\n\n\nTwo", "One\n\nTwo")]
    public void Common_markdown_reads_as_plain_text(string markdown, string expected)
    {
        Assert.Equal(expected, ReleaseNotes.ToPlainText(markdown));
    }

    [Theory]
    [InlineData("5 * 3 - 2 = 13")]
    [InlineData("Set TIMER_LENGTH to 25")]
    [InlineData("Costs #1 place")]
    public void Ordinary_punctuation_is_left_alone(string text)
    {
        Assert.Equal(text, ReleaseNotes.ToPlainText(text));
    }
}
