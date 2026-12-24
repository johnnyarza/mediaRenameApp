using MediaRenamer.Core.Naming;

namespace MediaRenamer.Core.Tests.Naming;

public class FileNameSanitizerTests
{
    [Theory]
    [InlineData("Mission: Impossible (1996)", " -", "Mission - Impossible (1996)")]
    [InlineData("Star Trek: Discovery", "", "Star Trek Discovery")]
    [InlineData("Re:Zero", " -", "Re -Zero")]
    [InlineData("What If...?", " -", "What If")]
    [InlineData("He Said \"No\"", " -", "He Said 'No'")]
    [InlineData("AC/DC | Live", " -", "AC-DC - Live")]
    [InlineData("Who*Are<You>", " -", "WhoAreYou")]
    [InlineData("  Too   many   spaces  ", " -", "Too many spaces")]
    [InlineData("Ends with dots...", " -", "Ends with dots")]
    [InlineData("Colon replacement with bad chars: x", " ?*", "Colon replacement with bad chars x")]
    public void Replaces_characters_windows_does_not_allow(string name, string colonReplacement, string expected)
    {
        Assert.Equal(expected, FileNameSanitizer.Sanitize(name, colonReplacement));
    }

    [Theory]
    [InlineData("CON", "CON_")]
    [InlineData("nul", "nul_")]
    [InlineData("COM1", "COM1_")]
    [InlineData("Con Air (1997)", "Con Air (1997)")]
    public void Avoids_reserved_names(string name, string expected)
    {
        Assert.Equal(expected, FileNameSanitizer.Sanitize(name));
    }

    [Fact]
    public void Shortens_very_long_names()
    {
        var result = FileNameSanitizer.Sanitize(new string('a', 300));

        Assert.Equal(FileNameSanitizer.MaxLength, result.Length);
    }

    [Theory]
    [InlineData("")]
    [InlineData("???")]
    public void Never_returns_an_empty_name(string name)
    {
        Assert.Equal("_", FileNameSanitizer.Sanitize(name));
    }
}
