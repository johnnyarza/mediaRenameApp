using MediaRenamer.Core.Music;
using MediaRenamer.Core.Planning;
using MediaRenamer.Core.Settings;

namespace MediaRenamer.Core.Tests.Music;

public class MusicPlannerTests
{
    private static readonly NamingSettings Naming = new();

    private static MusicTags Track(int? track, string? title, string? artist = "Radiohead", string? albumArtist = "Radiohead",
        string? album = "OK Computer", int? year = 1997, int? disc = null, int? discCount = null, bool compilation = false) =>
        new(artist, albumArtist, album, title, track, disc, discCount, year, compilation);

    [Fact]
    public void Names_a_track_from_its_tags()
    {
        var album = MusicPlanner.AlbumFromTags([Track(2, "Paranoid Android")]).Album!;

        var plan = MusicPlanner.PlanTrack("track02.FLAC", Track(2, "Paranoid Android"), album, Naming);

        Assert.Equal(RenameStatus.Ready, plan.Status);
        Assert.Equal("02 - Paranoid Android.flac", plan.NewName);
        Assert.Equal(new TrackNumber(null, 2), plan.Track);
        Assert.Equal(("Radiohead", "OK Computer (1997)"), MusicPlanner.Folders(album, Naming));
    }

    [Fact]
    public void Tracks_of_an_album_of_several_discs_get_the_disc_number()
    {
        var tracks = new[] { Track(1, "Back in the U.S.S.R.", disc: 1, discCount: 2), Track(5, "Helter Skelter", disc: 2, discCount: 2) };
        var album = MusicPlanner.AlbumFromTags(tracks).Album!;

        Assert.Equal(2, album.DiscCount);
        Assert.Equal("1-01 - Back in the U.S.S.R.mp3", MusicPlanner.PlanTrack("a.mp3", tracks[0], album, Naming).NewName);
        Assert.Equal("2-05 - Helter Skelter.mp3", MusicPlanner.PlanTrack("b.mp3", tracks[1], album, Naming).NewName);
    }

    [Fact]
    public void A_disc_number_alone_counts_too()
    {
        var album = MusicPlanner.AlbumFromTags([Track(1, "A", disc: 1), Track(1, "B", disc: 2)]).Album!;

        Assert.Equal(2, album.DiscCount);
    }

    [Fact]
    public void Without_an_album_artist_the_most_common_track_artist_is_used()
    {
        var album = MusicPlanner.AlbumFromTags(
        [
            Track(1, "A", albumArtist: null),
            Track(2, "B", albumArtist: null),
            Track(3, "C", artist: "Radiohead feat. Someone", albumArtist: null),
        ]).Album!;

        Assert.Equal("Radiohead", album.Artist);
        Assert.False(album.IsCompilation);
    }

    [Fact]
    public void A_compilation_goes_under_various_artists()
    {
        var mixed = MusicPlanner.AlbumFromTags(
        [
            Track(1, "A", artist: "Daft Punk", albumArtist: null),
            Track(2, "B", artist: "Moby", albumArtist: null),
            Track(3, "C", artist: "Air", albumArtist: null),
        ]).Album!;
        var flagged = MusicPlanner.AlbumFromTags([Track(1, "A", albumArtist: null, compilation: true)]).Album!;

        Assert.Equal(AlbumInfo.VariousArtists, mixed.Artist);
        Assert.True(mixed.IsCompilation);
        Assert.Equal(AlbumInfo.VariousArtists, flagged.Artist);
    }

    [Fact]
    public void An_album_artist_tag_wins_over_the_compilation_flag()
    {
        var album = MusicPlanner.AlbumFromTags([Track(1, "A", albumArtist: "Various Artists", compilation: true)]).Album!;

        Assert.Equal("Various Artists", album.Artist);
    }

    [Theory]
    [InlineData(null, "Radiohead", "The tags have no album name.")]
    [InlineData("OK Computer", null, "The tags have no artist.")]
    public void Says_what_is_missing(string? albumName, string? artist, string problem)
    {
        var (album, why) = MusicPlanner.AlbumFromTags([Track(1, "A", artist: artist, albumArtist: null, album: albumName)]);

        Assert.Null(album);
        Assert.Equal(problem, why);
    }

    [Fact]
    public void A_track_without_a_number_is_to_check_and_one_without_a_title_has_no_name()
    {
        var album = MusicPlanner.AlbumFromTags([Track(1, "A")]).Album!;

        var noNumber = MusicPlanner.PlanTrack("a.mp3", Track(null, "Airbag"), album, Naming);
        var noTitle = MusicPlanner.PlanTrack("b.mp3", Track(3, null), album, Naming);

        Assert.Equal(RenameStatus.Check, noNumber.Status);
        Assert.Equal("Airbag.mp3", noNumber.NewName);
        Assert.Equal(RenameStatus.NoMatch, noTitle.Status);
        Assert.Null(noTitle.NewName);
    }

    [Fact]
    public void A_track_matched_by_its_place_is_to_check_with_the_reason()
    {
        var album = MusicPlanner.AlbumFromTags([Track(1, "A")]).Album!;

        var plan = MusicPlanner.PlanTrack("a.mp3", Track(1, "Airbag"), album, Naming, checkNote: "By its place.");

        Assert.Equal((RenameStatus.Check, "By its place.", "01 - Airbag.mp3"), (plan.Status, plan.Message, plan.NewName));
    }

    [Fact]
    public void Names_are_made_safe_for_windows()
    {
        var tags = Track(1, "What/If: Part 1?", album: "AC/DC: Live", year: null);
        var album = MusicPlanner.AlbumFromTags([tags]).Album!;

        Assert.Equal("01 - What-If - Part 1.mp3", MusicPlanner.PlanTrack("x.mp3", tags, album, Naming).NewName);
        Assert.Equal("AC-DC - Live", MusicPlanner.Folders(album, Naming).AlbumFolder);
    }

    [Fact]
    public void The_most_common_year_is_the_album_year()
    {
        var album = MusicPlanner.AlbumFromTags([Track(1, "A", year: 1997), Track(2, "B", year: 1997), Track(3, "C", year: 2009)]).Album!;

        Assert.Equal(1997, album.Year);
    }
}
