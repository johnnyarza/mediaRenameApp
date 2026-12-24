using MediaRenamer.Core.Parsing;

namespace MediaRenamer.Core.Tests.Parsing;

public class FileNameParserTvTests
{
    [Theory]
    // Scene release names
    [InlineData("Severance.S02E05.1080p.ATVP.WEB-DL.DDP5.1.H.264-NTb.mkv", "Severance", null, 2, "5")]
    [InlineData("The.Last.of.Us.S01E03.Long.Long.Time.2160p.HMAX.WEB-DL.x265-GRP.mkv", "The Last of Us", null, 1, "3")]
    [InlineData("the.bear.s03e01.720p.web.h264-successfulcrab.mkv", "the bear", null, 3, "1")]
    [InlineData("Doctor.Who.2005.S01E01.Rose.DVDRip.XviD-GRP.avi", "Doctor Who", 2005, 1, "1")]
    [InlineData("Shogun.2024.S01E02.Servants.of.Two.Masters.1080p.DSNP.WEB-DL.mkv", "Shogun", 2024, 1, "2")]
    [InlineData("Mr.Robot.S01E01.eps1.0_hellofriend.mov.720p.WEB-DL.mkv", "Mr Robot", null, 1, "1")]
    // Tidy names with spaces
    [InlineData("Breaking Bad - S05E14 - Ozymandias.mkv", "Breaking Bad", null, 5, "14")]
    [InlineData("Mr. Robot - S02E01 - eps2.0_unm4sk-pt1.tc.mkv", "Mr. Robot", null, 2, "1")]
    [InlineData("The Office (US) - S02E01 - The Dundies.mkv", "The Office (US)", null, 2, "1")]
    [InlineData("Severance (2022) - S01E01 - Good News About Hell.mkv", "Severance", 2022, 1, "1")]
    [InlineData("Show Name S01 E02.mkv", "Show Name", null, 1, "2")]
    [InlineData("Show Name s1e2.mp4", "Show Name", null, 1, "2")]
    [InlineData("Show_Name_S01E02_720p.mkv", "Show Name", null, 1, "2")]
    // Specials
    [InlineData("Doctor Who - S00E05 - The Christmas Invasion.mkv", "Doctor Who", null, 0, "5")]
    // Multi-episode files
    [InlineData("Friends.S01E16E17.720p.BluRay.mkv", "Friends", null, 1, "16,17")]
    [InlineData("Lost - S01E01-E02 - Pilot.mkv", "Lost", null, 1, "1,2")]
    [InlineData("Show.S02E01-03.1080p.mkv", "Show", null, 2, "1,2,3")]
    [InlineData("Show.S01E01-E03.mkv", "Show", null, 1, "1,2,3")]
    // 1x02 style
    // Titles that are or contain numbers
    [InlineData("The 100 S01E01.mkv", "The 100", null, 1, "1")]
    [InlineData("9-1-1 S05E01.mkv", "9-1-1", null, 5, "1")]
    [InlineData("24 S01E01.mkv", "24", null, 1, "1")]
    [InlineData("Planet Earth II (2016) - S01E01 - Islands.mkv", "Planet Earth II", 2016, 1, "1")]
    [InlineData("Firefly 1x02 The Train Job.avi", "Firefly", null, 1, "2")]
    [InlineData("Show - 01x05 - Title.mkv", "Show", null, 1, "5")]
    [InlineData("Show 1x01-02.mkv", "Show", null, 1, "1,2")]
    [InlineData("Attack on Titan - 4x2.mkv", "Attack on Titan", null, 4, "2")]
    // Words
    [InlineData("Show Name Season 2 Episode 7.mkv", "Show Name", null, 2, "7")]
    [InlineData("Show Name - Season 1, Ep 3.mp4", "Show Name", null, 1, "3")]
    public void Reads_explicit_season_and_episode(string fileName, string title, int? year, int season, string episodes)
    {
        var parsed = FileNameParser.Parse(fileName);

        Assert.Equal(MediaKind.Episode, parsed.Kind);
        Assert.Equal(title, parsed.Title);
        Assert.Equal(year, parsed.Year);
        Assert.Equal(season, parsed.Season);
        Assert.Equal(ParseHelpers.Numbers(episodes), parsed.Episodes);
        Assert.Equal(EpisodeNumbering.Seasonal, parsed.Numbering);
        Assert.Equal(ParseConfidence.High, parsed.Confidence);
    }

    [Theory]
    [InlineData("Show Name 106.mkv", "Show Name", 1, 6)]
    [InlineData("Show.Name.215.HDTV.x264.avi", "Show Name", 2, 15)]
    [InlineData("Show Name 1012.mkv", "Show Name", 10, 12)]
    [InlineData("Seinfeld - 0101 - The Seinfeld Chronicles.avi", "Seinfeld", 1, 1)]
    public void Reads_a_bare_number_as_a_guess(string fileName, string title, int season, int episode)
    {
        var parsed = FileNameParser.Parse(fileName);

        Assert.Equal(MediaKind.Episode, parsed.Kind);
        Assert.Equal(title, parsed.Title);
        Assert.Equal(season, parsed.Season);
        Assert.Equal(new[] { episode }, parsed.Episodes);
        Assert.Equal(ParseConfidence.Guess, parsed.Confidence);
    }

    [Theory]
    [InlineData("Show Name - 05 - Some Title.mkv", "Show Name", 5, "Some Title")]
    [InlineData("Show Name - 51.mp4", "Show Name", 51, null)]
    [InlineData("Show Name -10 - Some Title.mp4", "Show Name", 10, "Some Title")]
    [InlineData("Show Name- 01 - Some Title.mp4", "Show Name", 1, "Some Title")]
    [InlineData("Show Name- 16.mp4", "Show Name", 16, null)]
    [InlineData("Show Name - 02 - Episode 2.mkv", "Show Name", 2, "Episode 2")]
    public void Reads_a_dash_number_that_ends_the_name_as_a_sure_absolute_episode(string fileName, string title, int episode, string? episodeTitle)
    {
        // The usual anime library style ("Show - 05 - Title"), seen hundreds of times in a real library.
        var parsed = FileNameParser.Parse(fileName);

        Assert.Equal(MediaKind.Episode, parsed.Kind);
        Assert.Equal(title, parsed.Title);
        Assert.Null(parsed.Season);
        Assert.Equal(new[] { episode }, parsed.Episodes);
        Assert.Equal(EpisodeNumbering.Absolute, parsed.Numbering);
        Assert.Equal(ParseConfidence.High, parsed.Confidence);
        Assert.Equal(episodeTitle, parsed.EpisodeTitle);
    }

    [Theory]
    [InlineData("Show Name E05.mkv", "Show Name", 5, null)]
    [InlineData("Show Name Episode 12.mkv", "Show Name", 12, null)]
    public void Reads_an_episode_without_a_season_as_absolute_and_asks_to_check(string fileName, string title, int episode, string? episodeTitle)
    {
        var parsed = FileNameParser.Parse(fileName);

        Assert.Equal(MediaKind.Episode, parsed.Kind);
        Assert.Equal(title, parsed.Title);
        Assert.Null(parsed.Season);
        Assert.Equal(new[] { episode }, parsed.Episodes);
        Assert.Equal(EpisodeNumbering.Absolute, parsed.Numbering);
        Assert.Equal(ParseConfidence.Guess, parsed.Confidence);
        Assert.Equal(episodeTitle, parsed.EpisodeTitle);
    }

    [Theory]
    [InlineData("Breaking Bad - S05E14 - Ozymandias.mkv", "Ozymandias")]
    [InlineData("The.Last.of.Us.S01E03.Long.Long.Time.2160p.HMAX.WEB-DL.x265-GRP.mkv", "Long Long Time")]
    [InlineData("Doctor.Who.2005.S01E01.Rose.DVDRip.XviD-GRP.avi", "Rose")]
    [InlineData("Firefly 1x02 The Train Job.avi", "The Train Job")]
    [InlineData("Severance.S02E05.1080p.ATVP.WEB-DL.DDP5.1.H.264-NTb.mkv", null)]
    [InlineData("Show.S01E01.mkv", null)]
    [InlineData("Dark.S01E01.Secrets.GERMAN.DL.1080p.WEB.mkv", "Secrets")]
    [InlineData("Twin Peaks (1990) - 1x03 - Zen, or the Skill to Catch a Killer.mkv", "Zen, or the Skill to Catch a Killer")]
    [InlineData("Show Name - S01E01 - 1000 Miles.mkv", "1000 Miles")]
    public void Reads_the_episode_title_when_the_name_has_one(string fileName, string? episodeTitle)
    {
        Assert.Equal(episodeTitle, FileNameParser.Parse(fileName).EpisodeTitle);
    }

    [Theory]
    [InlineData("Show Name - OVA 1 - The Tragedy.mp4", 1)]
    [InlineData("Show Name OVA 4 - A Choice (Part 1).mkv", 4)]
    [InlineData("Show Name - Special 20 - Goodbye (Part 1).mkv", 20)]
    public void Reads_an_ova_or_special_as_a_special_to_check(string fileName, int episode)
    {
        var parsed = FileNameParser.Parse(fileName);

        Assert.Equal(MediaKind.Episode, parsed.Kind);
        Assert.Equal("Show Name", parsed.Title);
        Assert.Equal(0, parsed.Season);
        Assert.Equal(new[] { episode }, parsed.Episodes);
        Assert.Equal(ParseConfidence.Guess, parsed.Confidence);
    }

    [Fact]
    public void Reads_two_cross_format_episodes_joined_with_and()
    {
        var parsed = FileNameParser.Parse("Scrubs - 6x21 & 6x22 - My Rabbit & My Point of No Return.avi");

        Assert.Equal(6, parsed.Season);
        Assert.Equal(new[] { 21, 22 }, parsed.Episodes);
        Assert.Equal("My Rabbit & My Point of No Return", parsed.EpisodeTitle);
    }

    [Fact]
    public void A_half_episode_is_only_a_guess()
    {
        var parsed = FileNameParser.Parse("Solo Leveling - 1x07.5.mkv");

        Assert.Equal(new[] { 7 }, parsed.Episodes);
        Assert.Equal(ParseConfidence.Guess, parsed.Confidence);
    }

    [Fact]
    public void A_year_too_far_ahead_is_part_of_the_title()
    {
        var parsed = FileNameParser.Parse("Maou 2099 - 01x1.mkv");

        Assert.Equal("Maou 2099", parsed.Title);
        Assert.Null(parsed.Year);
    }

    [Fact]
    public void A_stray_episode_word_before_the_number_is_not_part_of_the_title()
    {
        var parsed = FileNameParser.Parse("Tomodachi Game Episode - 1x01.mp4");

        Assert.Equal("Tomodachi Game", parsed.Title);
    }

    [Fact]
    public void Reads_an_oad_with_a_dash_as_a_special()
    {
        var parsed = FileNameParser.Parse("[Anime Time] Attack On Titan OAD - 02.mkv");

        Assert.Equal("Attack On Titan", parsed.Title);
        Assert.Equal(0, parsed.Season);
        Assert.Equal(new[] { 2 }, parsed.Episodes);
        Assert.Equal(ParseConfidence.Guess, parsed.Confidence);
    }
}
