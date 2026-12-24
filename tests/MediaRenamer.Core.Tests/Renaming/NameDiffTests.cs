using MediaRenamer.Core.Renaming;

namespace MediaRenamer.Core.Tests.Renaming;

public class NameDiffTests
{
    private static string Marked(IReadOnlyList<DiffPart> parts) =>
        string.Concat(parts.Select(p => p.Changed ? $"[{p.Text}]" : p.Text));

    [Fact]
    public void The_episode_part_that_changed_is_marked_on_both_sides()
    {
        var (before, after) = NameDiff.Compare("Dragon of 5000 Years - 2x01.mkv", "Dragon of 5,000 Years - S02E01 - Welcome to Asga!.mkv");

        Assert.Equal("Dragon of [5000] Years - [2x01].mkv", Marked(before));
        Assert.Equal("Dragon of [5,000] Years - [S02E01 - Welcome to Asga!].mkv", Marked(after));
    }

    [Fact]
    public void A_name_that_did_not_change_has_no_marks()
    {
        var (before, after) = NameDiff.Compare("Show - S01E01 - Pilot.mkv", "Show - S01E01 - Pilot.mkv");

        Assert.Equal([new DiffPart("Show - S01E01 - Pilot.mkv", false)], before);
        Assert.Equal(before, after);
    }

    [Fact]
    public void A_whole_new_name_is_marked_whole()
    {
        var (before, after) = NameDiff.Compare("abc.mkv", "Movie (2020).mkv");

        Assert.Equal("[abc].mkv", Marked(before));
        Assert.Equal("[Movie (2020)].mkv", Marked(after));
    }

    [Fact]
    public void A_folder_tag_is_marked_after_the_name()
    {
        var (before, after) = NameDiff.Compare("Gotham", "Gotham [tmdbid-60708]");

        Assert.Equal("Gotham", Marked(before));
        Assert.Equal("Gotham[ [tmdbid-60708]]", Marked(after));
    }

    [Theory]
    [InlineData(@"\\nas\Media\Animes\Frieren\Season 01", "Frieren › Season 01")]
    [InlineData(@"\\nas\Media\Movies\", "Media › Movies")]
    [InlineData(@"C:\dl", "C: › dl")]
    [InlineData("", "")]
    public void A_folder_is_shown_by_its_last_two_names(string folder, string expected) =>
        Assert.Equal(expected, NameDiff.ShortFolder(folder));
}
