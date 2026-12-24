using MediaRenamer.Core.Naming;
using MediaRenamer.Core.Settings;

namespace MediaRenamer.Core.Tests.Naming;

public class NameTemplateRenderTests
{
    private static readonly TemplateValues Pilot = new()
    {
        Show = "Breaking Bad",
        Year = 2008,
        Season = 1,
        Episodes = [1],
        Absolute = 1,
        Title = "Pilot",
        Resolution = "1080p",
    };

    [Theory]
    [InlineData("{Show} - S{Season:00}E{Episode:00} - {Title}", "Breaking Bad - S01E01 - Pilot")]
    [InlineData("{Show} ({Year}) - s{Season:00}e{Episode:00} - {Title}", "Breaking Bad (2008) - s01e01 - Pilot")]
    [InlineData("{Show} {Season}x{Episode:00}", "Breaking Bad 1x01")]
    [InlineData("{Show} - {Absolute:000} [{Resolution}]", "Breaking Bad - 001 [1080p]")]
    [InlineData("Season {Season:00}", "Season 01")]
    [InlineData("{SHOW} - S{season:00}E{EPISODE:00}", "Breaking Bad - S01E01")]
    public void Fills_tokens(string template, string expected)
    {
        Assert.Equal(expected, NameTemplate.Render(template, Pilot));
    }

    [Theory]
    [InlineData(MultiEpisodeStyle.Range, new[] { 16, 17 }, "Friends - S01E16-E17")]
    [InlineData(MultiEpisodeStyle.Range, new[] { 1, 2, 3 }, "Friends - S01E01-E03")]
    [InlineData(MultiEpisodeStyle.Chain, new[] { 16, 17 }, "Friends - S01E16E17")]
    [InlineData(MultiEpisodeStyle.Chain, new[] { 1, 2, 3 }, "Friends - S01E01E02E03")]
    public void Writes_multi_episode_numbers(MultiEpisodeStyle style, int[] episodes, string expected)
    {
        var values = new TemplateValues { Show = "Friends", Season = 1, Episodes = episodes };

        Assert.Equal(expected, NameTemplate.Render("{Show} - S{Season:00}E{Episode:00}", values, style));
    }

    [Fact]
    public void Repeats_the_letter_case_used_before_the_episode_token()
    {
        var values = new TemplateValues { Show = "Friends", Season = 1, Episodes = [16, 17] };

        Assert.Equal("Friends s01e16-e17", NameTemplate.Render("{Show} s{Season:00}e{Episode:00}", values));
    }

    [Theory]
    [InlineData("{Show} ({Year})", "Show")]
    [InlineData("{Show} - S{Season:00}E{Episode:00} - {Title}", "Show - S01E02")]
    [InlineData("{Show} [{Resolution}] - E{Episode:00}", "Show - E02")]
    public void Tidies_up_after_missing_values(string template, string expected)
    {
        var values = new TemplateValues { Show = "Show", Season = 1, Episodes = [2] };

        Assert.Equal(expected, NameTemplate.Render(template, values));
    }
}
