using MediaRenamer.Core.Parsing;

namespace MediaRenamer.Core.Tests.Parsing;

public class FileNameParserFolderTests
{
    [Fact]
    public void Takes_show_and_year_from_a_library_folder_when_the_file_has_no_title()
    {
        var parsed = FileNameParser.Parse(@"\\nas\Media\TvShows\Severance (2022) [tmdbid-95396]\Season 02\S02E05.mkv");

        Assert.Equal("Severance", parsed.Title);
        Assert.Equal(2022, parsed.Year);
        Assert.Equal(2, parsed.Season);
        Assert.Equal(new[] { 5 }, parsed.Episodes);
        Assert.Equal(ParseConfidence.High, parsed.Confidence);
    }

    [Theory]
    [InlineData(@"D:\TV\Show Name\Season 2\05.mkv", 2, 5)]
    [InlineData(@"D:\TV\Show Name\Season 2\Episode 05.mkv", 2, 5)]
    [InlineData(@"D:\TV\Show Name\S3\E07.mkv", 3, 7)]
    [InlineData(@"D:\TV\Show Name\Season 1\Show Name - 04 - Title.mkv", 1, 4)]
    [InlineData(@"D:\TV\Show Name\Season 2\Show Name 205.mkv", 2, 5)]
    [InlineData(@"D:\TV\Show Name\Specials\Show Name - 03.mkv", 0, 3)]
    public void Takes_the_season_from_a_season_folder(string path, int season, int episode)
    {
        var parsed = FileNameParser.Parse(path);

        Assert.Equal("Show Name", parsed.Title);
        Assert.Equal(season, parsed.Season);
        Assert.Equal(new[] { episode }, parsed.Episodes);
        Assert.Equal(EpisodeNumbering.Seasonal, parsed.Numbering);
        Assert.Equal(ParseConfidence.High, parsed.Confidence);
    }

    [Fact]
    public void Reads_the_season_from_a_release_folder()
    {
        var parsed = FileNameParser.Parse(@"D:\Downloads\Show.Name.S02.1080p.WEB-DL-GRP\Show.Name.E05.1080p.mkv");

        Assert.Equal("Show Name", parsed.Title);
        Assert.Equal(2, parsed.Season);
        Assert.Equal(new[] { 5 }, parsed.Episodes);
    }

    [Fact]
    public void Prefers_the_season_in_the_file_name_over_the_folder()
    {
        var parsed = FileNameParser.Parse(@"D:\TV\Show\Season 1\Show - S02E03.mkv");

        Assert.Equal(2, parsed.Season);
        Assert.Equal(new[] { 3 }, parsed.Episodes);
    }

    [Fact]
    public void Accepts_forward_slashes()
    {
        var parsed = FileNameParser.Parse("/media/tv/Show Name/Season 4/Show Name - S04E10.mkv");

        Assert.Equal("Show Name", parsed.Title);
        Assert.Equal(4, parsed.Season);
        Assert.Equal(new[] { 10 }, parsed.Episodes);
    }

    [Fact]
    public void Ignores_the_drive_letter_as_a_show_name()
    {
        var parsed = FileNameParser.Parse(@"C:\S01E01.mkv");

        Assert.Equal(string.Empty, parsed.Title);
        Assert.Equal(1, parsed.Season);
    }

    [Fact]
    public void Reads_a_leading_number_as_season_and_episode_inside_a_season_folder()
    {
        var parsed = FileNameParser.Parse(@"D:\TV\Scrubs\Scrubs Season 8\801 - My ABC's.avi");

        Assert.Equal("Scrubs", parsed.Title);
        Assert.Equal(8, parsed.Season);
        Assert.Equal(new[] { 1 }, parsed.Episodes);
        Assert.Equal("My ABC's", parsed.EpisodeTitle);
        Assert.Equal(ParseConfidence.High, parsed.Confidence);
    }

    [Fact]
    public void Does_not_read_the_number_after_season_as_an_episode()
    {
        var parsed = FileNameParser.Parse(@"D:\TV\The Rookie\Season 4\The Rookie Season 4 Watch Online.mp4");

        Assert.Empty(parsed.Episodes);
    }
}
