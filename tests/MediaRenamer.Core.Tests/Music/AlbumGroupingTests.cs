using MediaRenamer.Core.Music;

namespace MediaRenamer.Core.Tests.Music;

public class AlbumGroupingTests
{
    private static MusicTags Tags(string? artist, string? albumArtist, string? album) => new(artist, albumArtist, album, "T", 1, null, null, null);

    [Fact]
    public void Tracks_with_the_same_album_artist_and_album_are_one_album_wherever_they_are()
    {
        var a = AlbumGrouping.KeyFor(@"C:\dl\a\01.mp3", Tags("X", "Radiohead", "OK Computer"));
        var b = AlbumGrouping.KeyFor(@"C:\dl\b\02.mp3", Tags("Y", "radiohead", "OK computer"));

        Assert.Equal(a, b);
    }

    [Fact]
    public void Without_an_album_artist_tracks_of_one_folder_and_album_stay_together()
    {
        var a = AlbumGrouping.KeyFor(@"C:\dl\Hits\01.mp3", Tags("Daft Punk", null, "Hits"));
        var b = AlbumGrouping.KeyFor(@"C:\dl\Hits\02.mp3", Tags("Moby", null, "Hits"));
        var elsewhere = AlbumGrouping.KeyFor(@"C:\dl\Other\01.mp3", Tags("Moby", null, "Hits"));

        Assert.Equal(a, b);
        Assert.NotEqual(a, elsewhere);
    }

    [Fact]
    public void A_song_on_its_own_is_its_own_group_and_untagged_album_tracks_stay_together_by_folder()
    {
        var empty = MusicTags.Empty;
        var song = AlbumGrouping.KeyFor(@"C:\dl\Music\A Great Big World, Christina Aguilera - Say Something.mp3", empty);
        var other = AlbumGrouping.KeyFor(@"C:\dl\Music\Daft Punk - One More Time.mp3", empty);
        var track1 = AlbumGrouping.KeyFor(@"C:\dl\Rip\01 - Airbag.mp3", empty);
        var track2 = AlbumGrouping.KeyFor(@"C:\dl\Rip\02 - Paranoid Android.mp3", empty);

        Assert.NotEqual(song, other);
        Assert.Equal(track1, track2);
    }

    [Theory]
    [InlineData(@"C:\dl\Album\CD1\01.mp3", @"C:\dl\Album")]
    [InlineData(@"C:\dl\Album\Disc 2\01.mp3", @"C:\dl\Album")]
    [InlineData(@"C:\dl\Album\01.mp3", @"C:\dl\Album")]
    [InlineData(@"C:\dl\CD Collection\01.mp3", @"C:\dl\CD Collection")]
    public void The_album_folder_is_above_a_disc_folder(string path, string expected)
    {
        Assert.Equal(expected, AlbumGrouping.AlbumFolder(path));
    }

    [Fact]
    public void Discs_in_their_own_folders_stay_one_album()
    {
        var one = AlbumGrouping.KeyFor(@"C:\dl\Album\CD1\01.mp3", Tags("X", null, "Album"));
        var two = AlbumGrouping.KeyFor(@"C:\dl\Album\CD2\01.mp3", Tags("X", null, "Album"));

        Assert.Equal(one, two);
    }

    [Theory]
    [InlineData("cover.jpg", true)]
    [InlineData("Folder.JPG", true)]
    [InlineData("front.png", true)]
    [InlineData("AlbumArtSmall.jpg", true)]
    [InlineData("booklet.jpg", false)]
    [InlineData("cover.txt", false)]
    public void Knows_album_art_by_its_name(string name, bool expected)
    {
        Assert.Equal(expected, AlbumArt.IsAlbumArt(name));
    }
}
