using MediaRenamer.Core.Library;
using MediaRenamer.Core.Metadata;

namespace MediaRenamer.Core.Tests.Library;

public class LibraryFolderMatcherTests
{
    private static string? Find(params string[] folders) =>
        LibraryFolderMatcher.FindShowFolder(folders, "Breaking Bad (2008)", 1396, "Breaking Bad", 2008);

    [Theory]
    [InlineData("Breaking Bad (2008) [tmdbid-1396]")]
    [InlineData("Breaking Bad [tmdbid=1396]")]
    [InlineData("Anything {tmdb-1396}")]
    [InlineData("breaking bad (2008)")]
    [InlineData("Breaking Bad")]
    [InlineData("Breaking.Bad (2008) [imdbid-tt0903747]")]
    public void Finds_the_existing_show_folder(string folder)
    {
        Assert.Equal(folder, Find("Better Call Saul (2015)", folder));
    }

    [Fact]
    public void A_folder_tagged_with_the_id_wins_over_one_with_the_same_name()
    {
        Assert.Equal("BB [tmdbid-1396]", Find("Breaking Bad (2008)", "BB [tmdbid-1396]"));
    }

    [Theory]
    [InlineData("Breaking Bad (2008) [tmdbid-999]")]
    [InlineData("Breaking Bad (2021)")]
    [InlineData("Breaking Bad Extras")]
    public void Other_shows_do_not_match(string folder)
    {
        Assert.Null(Find(folder));
    }

    [Theory]
    [InlineData("Season 1", 1)]
    [InlineData("Season 01", 1)]
    [InlineData("season 12", 12)]
    [InlineData("Series 2", 2)]
    [InlineData("S03", 3)]
    [InlineData("Specials", 0)]
    [InlineData("Season 00", 0)]
    public void Finds_the_existing_season_folder(string folder, int season)
    {
        Assert.Equal(folder, LibraryFolderMatcher.FindSeasonFolder(["Extras", folder], season));
    }

    [Fact]
    public void Another_season_does_not_match()
    {
        Assert.Null(LibraryFolderMatcher.FindSeasonFolder(["Season 1", "Season 10", "Extras"], 2));
    }

    [Theory]
    [InlineData("Dexter Resurrection (2025) [tvdbid-452595]", "tvdbid", "452595")]
    [InlineData("Dexter Resurrection {tvdb-452595}", "tvdbid", "452595")]
    [InlineData("Dexter Resurrection [imdbid-tt33043892]", "imdbid", "tt33043892")]
    public void Reads_TheTVDB_and_IMDb_tags(string folder, string kind, string value)
    {
        Assert.Equal(new FolderId(kind, value), LibraryFolderMatcher.OtherIdTag(folder));
        Assert.Null(LibraryFolderMatcher.IdTag(folder));
    }

    [Fact]
    public void A_show_TMDB_does_not_have_matches_its_own_tag_and_no_TMDB_tagged_folder()
    {
        string[] folders = ["Dexter Resurrection [tmdbid-259909]", "Dexter: Resurrection [tvdbid-452595]"];

        Assert.Equal("Dexter: Resurrection [tvdbid-452595]",
            LibraryFolderMatcher.FindShowFolder(folders, "Dexter - Resurrection (2025)", 0, "Dexter: Resurrection", 2025, FolderId.Tvdb(452595)));
        Assert.Null(LibraryFolderMatcher.FindShowFolder(folders[..1], "Dexter - Resurrection (2025)", 0, "Dexter: Resurrection", 2025, FolderId.Tvdb(452595)));
    }
}
