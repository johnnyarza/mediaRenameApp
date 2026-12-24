using MediaRenamer.Core.Music;

namespace MediaRenamer.Core.Tests.Music;

public class TagChangeTests
{
    private static readonly MusicTags MusicBrainz = new("Radiohead", "Radiohead", "OK Computer", "Paranoid Android", 2, 1, 1, 1997, MusicBrainzReleaseId: "b1392450");

    [Fact]
    public void Good_tags_need_no_change()
    {
        Assert.Null(TagChange.Between(MusicBrainz, MusicBrainz));
    }

    [Fact]
    public void Only_missing_or_different_values_are_written_and_the_old_ones_kept_for_undo()
    {
        var file = new MusicTags("radiohead", null, "OK Computer", null, null, null, null, 1997, MusicBrainzReleaseId: "b1392450");

        var change = TagChange.Between(file, MusicBrainz);

        Assert.NotNull(change);
        Assert.Equal(
            new Dictionary<TagField, string?> { [TagField.Title] = "Paranoid Android", [TagField.Artist] = "Radiohead", [TagField.AlbumArtist] = "Radiohead", [TagField.Track] = "2" },
            change.Write.Values);
        Assert.Equal(
            new Dictionary<TagField, string?> { [TagField.Title] = null, [TagField.Artist] = "radiohead", [TagField.AlbumArtist] = null, [TagField.Track] = null },
            change.Restore.Values);
        Assert.Equal("title, artist, album artist and track number", change.Write.Describe());
    }

    [Fact]
    public void Disc_numbers_are_written_for_albums_of_more_than_one_disc_or_files_that_have_one()
    {
        var single = MusicBrainz with { Title = null };
        var twoDiscs = MusicBrainz with { Disc = 2, DiscCount = 2 };

        Assert.DoesNotContain(TagField.Disc, TagChange.Between(single, MusicBrainz)!.Write.Values.Keys);
        Assert.Contains(TagField.DiscCount, TagChange.Between(MusicBrainz with { Disc = null, DiscCount = null }, twoDiscs)!.Write.Values.Keys);
        Assert.Contains(TagField.Disc, TagChange.Between(MusicBrainz with { Disc = 3 }, MusicBrainz)!.Write.Values.Keys);
    }

    [Fact]
    public void A_value_MusicBrainz_does_not_have_is_left_as_it_is()
    {
        Assert.Null(TagChange.Between(MusicBrainz, MusicBrainz with { Year = null }));
    }
}
