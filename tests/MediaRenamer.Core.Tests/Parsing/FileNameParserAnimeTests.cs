using MediaRenamer.Core.Parsing;

namespace MediaRenamer.Core.Tests.Parsing;

public class FileNameParserAnimeTests
{
    [Theory]
    [InlineData("[SubsPlease] Jujutsu Kaisen - 24 (1080p) [A1B2C3D4].mkv", "SubsPlease", "Jujutsu Kaisen", 24)]
    [InlineData("[Erai-raws] Sousou no Frieren - 28 [1080p][Multiple Subtitle][ABCD1234].mkv", "Erai-raws", "Sousou no Frieren", 28)]
    [InlineData("[HorribleSubs] One Piece - 1000 [720p].mkv", "HorribleSubs", "One Piece", 1000)]
    [InlineData("[Judas] Mob Psycho 100 - 05 [1080p][HEVC x265 10bit].mkv", "Judas", "Mob Psycho 100", 5)]
    [InlineData("[SubsPlease] Shingeki no Kyojin (The Final Season) - 76 (1080p) [12345678].mkv", "SubsPlease", "Shingeki no Kyojin (The Final Season)", 76)]
    [InlineData("[Group]_Show_Name_-_07_[720p].mkv", "Group", "Show Name", 7)]
    [InlineData("[Group] Show Name 08 [1080p].mkv", "Group", "Show Name", 8)]
    [InlineData("[Group] Show Name - 105 END (BD 1080p).mkv", "Group", "Show Name", 105)]
    [InlineData("[ASW] Kaiju No. 8 - 12 [1080p HEVC][C1D2E3F4].mkv", "ASW", "Kaiju No. 8", 12)]
    [InlineData("[SubsPlease] 86 - Eighty Six - 23 (1080p).mkv", "SubsPlease", "86 - Eighty Six", 23)]
    public void Reads_absolute_numbers_after_a_group_tag(string fileName, string group, string title, int episode)
    {
        var parsed = FileNameParser.Parse(fileName);

        Assert.Equal(MediaKind.Episode, parsed.Kind);
        Assert.Equal(group, parsed.ReleaseGroup);
        Assert.Equal(title, parsed.Title);
        Assert.Null(parsed.Season);
        Assert.Equal(new[] { episode }, parsed.Episodes);
        Assert.Equal(EpisodeNumbering.Absolute, parsed.Numbering);
        Assert.Equal(ParseConfidence.High, parsed.Confidence);
        Assert.Null(parsed.EpisodeTitle);
    }

    [Theory]
    [InlineData("[SubsPlease] Oshi no Ko S2 - 03 (1080p) [ABCDEF12].mkv", "Oshi no Ko", 2, 3)]
    [InlineData("[Group] Show Name Season 2 - 05 [1080p].mkv", "Show Name", 2, 5)]
    [InlineData("[Group] Show Name 2nd Season - 11 [720p].mkv", "Show Name", 2, 11)]
    [InlineData("[Group] Show Name - S03E04 [1080p].mkv", "Show Name", 3, 4)]
    public void Reads_a_season_when_the_name_has_one(string fileName, string title, int season, int episode)
    {
        var parsed = FileNameParser.Parse(fileName);

        Assert.Equal(title, parsed.Title);
        Assert.Equal(season, parsed.Season);
        Assert.Equal(new[] { episode }, parsed.Episodes);
        Assert.Equal(EpisodeNumbering.Seasonal, parsed.Numbering);
        Assert.Equal(ParseConfidence.High, parsed.Confidence);
    }

    [Theory]
    [InlineData("[Group] Show Name - 05v2 [1080p].mkv", 5, 2)]
    [InlineData("[Group] Show Name - 12v3.mkv", 12, 3)]
    [InlineData("[Group] Show Name - 05 [v2][1080p].mkv", 5, 2)]
    [InlineData("[Group] Show Name - 05 [1080p].mkv", 5, 1)]
    public void Reads_the_release_version(string fileName, int episode, int version)
    {
        var parsed = FileNameParser.Parse(fileName);

        Assert.Equal(new[] { episode }, parsed.Episodes);
        Assert.Equal(version, parsed.Version);
    }

    [Fact]
    public void Reads_a_batch_of_two_episodes()
    {
        var parsed = FileNameParser.Parse("[Group] Show Name - 01-02 [1080p].mkv");

        Assert.Equal(new[] { 1, 2 }, parsed.Episodes);
        Assert.Null(parsed.EpisodeTitle);
    }

    [Fact]
    public void Keeps_the_year_of_a_show_out_of_the_title()
    {
        var parsed = FileNameParser.Parse("[Group] Show Name (2019) - 03 [1080p].mkv");

        Assert.Equal("Show Name", parsed.Title);
        Assert.Equal(2019, parsed.Year);
        Assert.Equal(new[] { 3 }, parsed.Episodes);
    }

    [Theory]
    [InlineData("Kenka Dokugaku - 10 (1080p) [5134AF6D].mkv", "Kenka Dokugaku", 10)]
    [InlineData("Spice and Wolf (2024) - 03 (1080p) [096F7720].mkv", "Spice and Wolf", 3)]
    public void A_checksum_tag_marks_an_anime_release_without_a_group(string fileName, string title, int episode)
    {
        var parsed = FileNameParser.Parse(fileName);

        Assert.Equal(title, parsed.Title);
        Assert.Equal(new[] { episode }, parsed.Episodes);
        Assert.Equal(EpisodeNumbering.Absolute, parsed.Numbering);
        Assert.Equal(ParseConfidence.High, parsed.Confidence);
    }
}
