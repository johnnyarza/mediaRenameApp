using MediaRenamer.Core.Parsing;

namespace MediaRenamer.Core.Tests.Parsing;

public class FileNameParserDetailsTests
{
    [Theory]
    [InlineData("Show.S01E01.1080p.WEB.mkv", "1080p")]
    [InlineData("Show.S01E01.720p.HDTV.mkv", "720p")]
    [InlineData("Movie.2020.2160p.UHD.BluRay.mkv", "2160p")]
    [InlineData("Movie 2020 4K.mkv", "2160p")]
    [InlineData("[Group] Show - 01 [1920x1080].mkv", "1080p")]
    [InlineData("Show - S01E01 - Pilot.mkv", null)]
    public void Reads_the_resolution(string fileName, string? resolution)
    {
        Assert.Equal(resolution, FileNameParser.Parse(fileName).Resolution);
    }

    [Theory]
    [InlineData("Severance.S02E05.1080p.ATVP.WEB-DL.DDP5.1.H.264-NTb.mkv", "NTb")]
    [InlineData("Inception.2010.1080p.BluRay.x264-SPARKS.mkv", "SPARKS")]
    [InlineData("[SubsPlease] Show - 01 (1080p).mkv", "SubsPlease")]
    [InlineData("Spider-Man (2002).mkv", null)]
    [InlineData("Breaking Bad - S05E14 - Ozymandias.mkv", null)]
    public void Reads_the_release_group(string fileName, string? group)
    {
        Assert.Equal(group, FileNameParser.Parse(fileName).ReleaseGroup);
    }

    [Theory]
    [InlineData("Show.S01E01.REPACK.1080p.WEB.mkv", 2)]
    [InlineData("Show.S01E01.PROPER.720p.HDTV.mkv", 2)]
    [InlineData("Show.S01E01.REPACK2.1080p.WEB.mkv", 3)]
    [InlineData("Show.S01E01v2.mkv", 2)]
    [InlineData("Show.S01E01.1080p.WEB.mkv", 1)]
    public void Reads_repacks_as_newer_versions(string fileName, int version)
    {
        Assert.Equal(version, FileNameParser.Parse(fileName).Version);
    }

    [Theory]
    [InlineData("Show.S01E01.MKV", ".mkv")]
    [InlineData("Show - S01E01.mp4", ".mp4")]
    public void Reads_the_extension_in_lower_case(string fileName, string extension)
    {
        Assert.Equal(extension, FileNameParser.Parse(fileName).Extension);
    }

    [Theory]
    [InlineData("")]
    [InlineData(@"\")]
    [InlineData(".mkv")]
    public void Returns_an_empty_result_for_names_with_nothing_in_them(string fileName)
    {
        var parsed = FileNameParser.Parse(fileName);

        Assert.Equal(MediaKind.Unknown, parsed.Kind);
        Assert.Equal(string.Empty, parsed.Title);
        Assert.Empty(parsed.Episodes);
    }
}
