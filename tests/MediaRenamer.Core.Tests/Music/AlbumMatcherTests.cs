using MediaRenamer.Core.Music;

namespace MediaRenamer.Core.Tests.Music;

public class AlbumMatcherTests
{
    private static readonly AlbumRelease OkComputer = new("r", "OK Computer", "Radiohead", 1997,
    [
        new ReleaseTrack(1, 1, "Airbag", "Radiohead"),
        new ReleaseTrack(1, 2, "Paranoid Android", "Radiohead"),
        new ReleaseTrack(1, 3, "Subterranean Homesick Alien", "Radiohead"),
    ]);

    private static readonly AlbumRelease TwoDiscs = new("r2", "Hits", "Various Artists", 2001,
    [
        new ReleaseTrack(1, 1, "Digital Love", "Daft Punk"),
        new ReleaseTrack(1, 2, "Porcelain", "Moby"),
        new ReleaseTrack(2, 1, "Kelly Watch the Stars", "Air"),
        new ReleaseTrack(2, 2, "Clint Eastwood", "Gorillaz"),
    ]);

    private static (string Path, MusicTags Tags) File(string path, int? track = null, string? title = null, int? disc = null) =>
        (path, new MusicTags(null, null, null, title, track, disc, null, null));

    private static string[] Titles(IReadOnlyList<TrackMatch> matches) => [.. matches.Select(m => m.Track?.Title ?? "(none)")];

    [Theory]
    [InlineData("Radiohead - OK Computer (1997) [FLAC]", "Radiohead", "OK Computer")]
    [InlineData("Radiohead_-_OK_Computer_[320kbps]", "Radiohead", "OK Computer")]
    [InlineData("OK Computer (Deluxe Edition)", null, "OK Computer")]
    [InlineData("Kid A", null, "Kid A")]
    public void Reads_artist_and_album_from_a_folder_name(string folder, string? artist, string album)
    {
        Assert.Equal((artist, album), AlbumMatcher.FromFolderName(folder));
    }

    [Fact]
    public void Searches_with_the_tags_else_the_folder_name()
    {
        var tagged = new[] { (@"C:\dl\x\01.mp3", new MusicTags("Radiohead", null, "OK Computer", null, null, null, null, null)) };
        var bare = new[] { File(@"C:\dl\Radiohead - OK Computer [MP3]\CD1\01.mp3") };
        var nothing = new[] { File(@"C:\dl\[MP3]\01.mp3") };

        Assert.Equal(("Radiohead", "OK Computer"), AlbumMatcher.QueryFor(tagged));
        Assert.Equal(("Radiohead", "OK Computer"), AlbumMatcher.QueryFor(bare));
        Assert.Null(AlbumMatcher.QueryFor(nothing));
    }

    [Fact]
    public void Picks_the_best_album_with_as_many_tracks_as_files()
    {
        AlbumListing Listing(string id, int tracks, int score) => new(id, "OK Computer", "Radiohead", 1997, tracks, 1, "CD", null, score);

        var pick = AlbumMatcher.Pick([Listing("deluxe", 23, 100), Listing("cd", 12, 98), Listing("other", 12, 90)], 12);
        var unsure = AlbumMatcher.Pick([Listing("deluxe", 23, 100)], 12);

        Assert.Equal(("cd", true), (pick?.Listing.Id, pick?.IsSure));
        Assert.Equal(("deluxe", false), (unsure?.Listing.Id, unsure?.IsSure));
        Assert.Null(AlbumMatcher.Pick([Listing("weak", 12, 60)], 12));
    }

    [Fact]
    public void An_album_found_by_name_must_have_that_name_an_edition_aside()
    {
        AlbumListing Listing(string id, string title) => new(id, title, "X", 2017, 8, 1, "CD", null, 100);

        Assert.Null(AlbumMatcher.Pick([Listing("m", "Music! Music! Music!")], 1, "Music"));
        Assert.Equal("d", AlbumMatcher.Pick([Listing("d", "OK Computer (Deluxe Edition)")], 8, "OK Computer")?.Listing.Id);
    }

    [Theory]
    [InlineData("A Great Big World, Christina Aguilera - Say Something - Copy.mp3", "A Great Big World, Christina Aguilera", "Say Something")]
    [InlineData("Daft Punk - One More Time (Official Video) [320kbps].mp3", "Daft Punk", "One More Time")]
    [InlineData("2Pac - Changes (1).mp3", "2Pac", "Changes")]
    [InlineData("Radiohead_-_Airbag.flac", "Radiohead", "Airbag")]
    public void Reads_a_songs_artist_and_title_from_its_file_name(string name, string artist, string title)
    {
        Assert.Equal((artist, title), AlbumMatcher.SongQueryFor((Path.Combine(@"C:\dl\Music", name), MusicTags.Empty)));
    }

    [Theory]
    [InlineData("05 - Airbag.mp3")]
    [InlineData("1-05 Airbag.mp3")]
    [InlineData("Airbag.mp3")]
    public void A_track_number_first_or_no_artist_is_not_a_song_on_its_own(string name)
    {
        Assert.Null(AlbumMatcher.SongQueryFor((Path.Combine(@"C:\dl", name), MusicTags.Empty)));
    }

    [Fact]
    public void A_songs_tags_come_before_its_file_name_and_an_album_tag_means_an_album()
    {
        var tagged = new MusicTags("Moby", null, null, "Porcelain", null, null, null, null);

        Assert.Equal(("Moby", "Porcelain"), AlbumMatcher.SongQueryFor((@"C:\dl\x - y.mp3", tagged)));
        Assert.Null(AlbumMatcher.SongQueryFor((@"C:\dl\x - y.mp3", tagged with { Album = "Play" })));
    }

    [Theory]
    [InlineData("A Great Big World, Christina Aguilera", "A Great Big World")]
    [InlineData("Daft Punk feat. Romanthony", "Daft Punk")]
    [InlineData("Moby", "Moby")]
    public void The_first_artist_is_searched_for(string artist, string main)
    {
        Assert.Equal(main, AlbumMatcher.MainArtist(artist));
    }

    /// <summary>What MusicBrainz lists for "Say Something" by A Great Big World (December 2026), trimmed.</summary>
    private static readonly AlbumListing[] SaySomething =
    [
        new("now66", "Now That's What I Call Music! 66", "Various Artists", 2014, 21, 1, "CD", "GB", 100)
        {
            Track = new ReleaseTrack(1, 15, "Say Something", "A Great Big World"),
            Kind = ReleaseKind.Compilation,
        },
        new("album", "Is There Anybody Out There?", "A Great Big World", 2014, 13, 1, "Digital Media", "XW", 100)
        {
            Track = new ReleaseTrack(1, 5, "Say Something", "A Great Big World"),
        },
        new("album", "Is There Anybody Out There?", "A Great Big World", 2014, 13, 1, "Digital Media", "XW", 83)
        {
            Track = new ReleaseTrack(1, 13, "Say Something", "A Great Big World & Christina Aguilera"),
        },
        new("single", "Say Something", "A Great Big World & Christina Aguilera", 2013, 1, 1, "Digital Media", "XW", 83)
        {
            Track = new ReleaseTrack(1, 1, "Say Something", "A Great Big World & Christina Aguilera"),
            Kind = ReleaseKind.Single,
        },
        new("remix", "Say Something (Remixes)", "Christina Aguilera & A Great Big World", 2014, 4, 1, "Digital Media", "XW", 71)
        {
            Track = new ReleaseTrack(1, 2, "Say Something (Riddler Club Mix)", "Christina Aguilera & A Great Big World"),
            Kind = ReleaseKind.Ep,
        },
    ];

    [Fact]
    public void A_song_goes_to_its_artists_album_on_the_track_with_the_same_artists()
    {
        var both = AlbumMatcher.PickTrack(SaySomething, "A Great Big World, Christina Aguilera", "Say Something");
        var solo = AlbumMatcher.PickTrack(SaySomething, "A Great Big World", "Say Something (feat. Someone)");

        Assert.Equal(("album", 13, true), (both?.Listing.Id, both?.Listing.Track?.Number, both?.IsSure));
        Assert.Equal(("album", 5), (solo?.Listing.Id, solo?.Listing.Track?.Number));
        Assert.Null(AlbumMatcher.PickTrack(SaySomething, "Adele", "Say Something"));
    }

    [Fact]
    public void Lines_up_files_by_their_tag_numbers_and_titles()
    {
        var matches = AlbumMatcher.AssignTracks(OkComputer,
        [
            File("c.mp3", track: 3),
            File("a.mp3", title: "airbag"),
            File("b.mp3", track: 7, title: "Paranoid Android"), // A wrong number, but the title says which.
        ]);

        Assert.Equal(["Subterranean Homesick Alien", "Airbag", "Paranoid Android"], Titles(matches));
        Assert.All(matches, m => Assert.True(m.IsSure));
    }

    [Fact]
    public void Without_tags_the_file_names_number_or_title_then_the_place_says_which_track()
    {
        var matches = AlbumMatcher.AssignTracks(OkComputer,
        [
            File("Radiohead - 02 - Paranoid Android.mp3"),
            File("03.mp3"),
            File("track.mp3"),
        ]);

        Assert.Equal(["Paranoid Android", "Subterranean Homesick Alien", "Airbag"], Titles(matches));
        Assert.Equal([true, false, false], matches.Select(m => m.IsSure));
    }

    [Fact]
    public void Discs_come_from_disc_folders_or_numbers_like_1_05_and_105()
    {
        var matches = AlbumMatcher.AssignTracks(TwoDiscs,
        [
            File(@"C:\Hits\CD2\01.mp3"),
            File(@"C:\Hits\1-02 x.mp3"),
            File(@"C:\Hits\202 y.mp3"),
            File(@"C:\Hits\CD1\z.mp3", track: 1),
        ]);

        Assert.Equal(["Kelly Watch the Stars", "Porcelain", "Clint Eastwood", "Digital Love"], Titles(matches));
    }

    [Fact]
    public void A_track_goes_to_one_file_and_files_left_over_get_none()
    {
        var matches = AlbumMatcher.AssignTracks(OkComputer,
        [
            File("1.mp3", track: 1),
            File("1 copy.mp3", track: 1),
            File("bonus.mp3", title: "Lift"),
            File("x.mp3", title: "Something else"),
        ]);

        Assert.Equal("Airbag", matches[0].Track?.Title);
        Assert.Null(matches[2].Track);
        Assert.Null(matches[3].Track);
    }

    private static readonly AlbumRelease WithLengths = new("r3", "Daybreak", "Some Band", 2017,
    [
        new ReleaseTrack(1, 1, "Morning", "Some Band", TimeSpan.Parse("00:03:47")),
        new ReleaseTrack(1, 5, "Someone to Stay", "Some Band", TimeSpan.Parse("00:04:14")),
        new ReleaseTrack(1, 11, "Daybreak", "Some Band", TimeSpan.Parse("00:04:02")),
    ]);

    private static (string Path, MusicTags Tags) Tagged(string path, int track, string title, string length) =>
        (path, new MusicTags("Some Band", "Some Band", "Daybreak", title, track, 1, null, 2017, Length: TimeSpan.Parse(length)));

    [Fact]
    public void Two_files_tagged_as_the_same_track_are_told_apart_by_length_and_the_other_goes_by_its_file_name()
    {
        // The first file was tagged wrongly elsewhere: its name and length say it is the title track.
        var matches = AlbumMatcher.AssignTracks(WithLengths,
        [
            Tagged("Some Band - Daybreak.mp3", 5, "Someone to Stay", "00:04:08"),
            Tagged("Some Band - Someone To Stay.mp3", 5, "Someone To Stay", "00:04:14"),
        ]);

        Assert.Equal(["Daybreak", "Someone to Stay"], Titles(matches));
        Assert.Equal([false, true], matches.Select(m => m.IsSure)); // The file name against its tags: a guess to check.
    }

    [Fact]
    public void Of_two_files_tagged_as_the_same_track_the_one_whose_name_says_it_wins_whatever_the_length()
    {
        var matches = AlbumMatcher.AssignTracks(WithLengths,
        [
            File("a - Daybreak.mp3", track: 5, title: "Someone to Stay"),
            File("b - Someone to Stay.mp3", track: 5, title: "Someone to Stay"),
        ]);

        Assert.Equal(["Daybreak", "Someone to Stay"], Titles(matches));
    }

    [Fact]
    public void Two_files_tagged_as_the_same_track_with_nothing_to_tell_them_apart_get_no_sure_track()
    {
        var matches = AlbumMatcher.AssignTracks(WithLengths,
        [
            File("x.mp3", track: 5, title: "Someone to Stay"),
            File("y.mp3", track: 5, title: "Someone to Stay"),
        ]);

        Assert.DoesNotContain(matches, m => m.IsSure);
    }

    [Fact]
    public void A_tag_title_the_album_lacks_leaves_the_file_name_to_say_the_track()
    {
        var matches = AlbumMatcher.AssignTracks(WithLengths, [File("Some Band - Morning.mp3", title: "Mornin (demo)")]);

        Assert.Equal(["Morning"], Titles(matches));
        Assert.False(matches[0].IsSure);
    }

    [Fact]
    public void Tags_giving_two_files_the_same_disc_and_track_are_spotted()
    {
        MusicTags Tags(int track, int? disc = null) => new(null, null, "A", "t", track, disc, null, null);

        Assert.True(AlbumMatcher.TracksClaimedTwice([Tags(5), Tags(5, 1)]));
        Assert.False(AlbumMatcher.TracksClaimedTwice([Tags(5, 1), Tags(5, 2), Tags(6)]));
    }

    [Fact]
    public void The_tracks_title_numbers_and_artists_replace_the_files_tags()
    {
        var tags = new MusicTags("Moby?", null, "Hitz", "porcelain", 9, null, null, 1999, HasCover: true);

        var named = AlbumMatcher.TagsFor(tags, TwoDiscs.Tracks[1], TwoDiscs);
        var album = AlbumMatcher.AlbumOf(TwoDiscs, "MusicBrainz");

        Assert.Equal(new MusicTags("Moby", "Various Artists", "Hits", "Porcelain", 2, 1, 2, 2001, HasCover: true), named);
        Assert.Equal((2, true, "MusicBrainz"), (album.DiscCount, album.IsCompilation, album.Source));
    }
}
