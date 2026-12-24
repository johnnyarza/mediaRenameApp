using MediaRenamer.Core.Parsing;

namespace MediaRenamer.Core.Tests.Parsing;

public class FileNameParserMovieTests
{
    [Theory]
    [InlineData("Blade.Runner.1982.The.Final.Cut.1080p.BluRay.mkv", "Final Cut", null)]
    [InlineData("Aliens.1986.Directors.Cut.720p.mkv", "Director's Cut", null)]
    [InlineData("The Lord of the Rings (2001) - Extended Edition - part2.mkv", "Extended Edition", 2)]
    [InlineData("Heat.1995.DVDRip.XviD.CD1.avi", null, 1)]
    [InlineData("Heat (1995) - part2.mkv", null, 2)]
    [InlineData("Harry Potter and the Deathly Hallows Part 1 (2010).mkv", null, null)]
    [InlineData("Movie.2010.DVD9.mkv", null, null)]
    public void Reads_the_edition_and_part_after_the_year(string fileName, string? edition, int? part)
    {
        var parsed = FileNameParser.Parse(fileName);

        Assert.Equal(MediaKind.Movie, parsed.Kind);
        Assert.Equal(edition, parsed.Edition);
        Assert.Equal(part, parsed.Part);
    }

    [Theory]
    [InlineData("Inception.2010.1080p.BluRay.x264-SPARKS.mkv", "Inception", 2010)]
    [InlineData("The Matrix (1999).mkv", "The Matrix", 1999)]
    [InlineData("The Matrix (1999) [tmdbid-603].mkv", "The Matrix", 1999)]
    [InlineData("Dune.Part.Two.2024.2160p.WEB-DL.DDP5.1.Atmos.DV.HDR.H.265-FLUX.mkv", "Dune Part Two", 2024)]
    [InlineData("2001.A.Space.Odyssey.1968.1080p.BluRay.mkv", "2001 A Space Odyssey", 1968)]
    [InlineData("Blade Runner 2049 (2017).mkv", "Blade Runner 2049", 2017)]
    [InlineData("1917 (2019) 2160p.mkv", "1917", 2019)]
    [InlineData("Fahrenheit 451 (2018).mkv", "Fahrenheit 451", 2018)]
    [InlineData("Apollo.13.1995.REMASTERED.1080p.BluRay.mkv", "Apollo 13", 1995)]
    [InlineData("Spider-Man.Across.the.Spider-Verse.2023.1080p.WEB-DL.mkv", "Spider-Man Across the Spider-Verse", 2023)]
    [InlineData("Star Wars Episode IV - A New Hope (1977).mkv", "Star Wars Episode IV - A New Hope", 1977)]
    [InlineData("Amélie (2001).mkv", "Amélie", 2001)]
    public void Reads_title_and_year(string fileName, string title, int year)
    {
        var parsed = FileNameParser.Parse(fileName);

        Assert.Equal(MediaKind.Movie, parsed.Kind);
        Assert.Equal(title, parsed.Title);
        Assert.Equal(year, parsed.Year);
        Assert.Empty(parsed.Episodes);
        Assert.Equal(EpisodeNumbering.None, parsed.Numbering);
    }

    [Theory]
    [InlineData("Inception.mkv", "Inception")]
    [InlineData("Apollo 13.mkv", "Apollo 13")]
    [InlineData("Charlottes Web.mkv", "Charlottes Web")]
    [InlineData("1917.mkv", "1917")]
    public void Leaves_names_without_episode_or_year_as_unknown(string fileName, string title)
    {
        var parsed = FileNameParser.Parse(fileName);

        Assert.Equal(MediaKind.Unknown, parsed.Kind);
        Assert.Equal(title, parsed.Title);
        Assert.Null(parsed.Year);
        Assert.Equal(ParseConfidence.None, parsed.Confidence);
    }
}
