using MediaRenamer.Core.Metadata;
using MediaRenamer.Core.Music;
using MediaRenamer.Providers.MusicBrainz;
using MediaRenamer.Providers.Tests.TestHelpers;

namespace MediaRenamer.Providers.Tests.MusicBrainz;

/// <summary>MusicBrainz answers, trimmed to what the app reads.</summary>
public class MusicBrainzClientTests
{
    private static MusicBrainzClient Client(StubHttpHandler http) =>
        new(new HttpClient(http) { BaseAddress = MusicBrainzClient.DefaultBaseAddress }, new InMemoryResponseCache(), TimeProvider.System, TimeSpan.Zero);

    [Fact]
    public async Task Searches_releases_by_album_and_artist()
    {
        var http = new StubHttpHandler().Returns("""
            {"created":"2026-12-23T00:00:00Z","count":2,"releases":[
              {"id":"b1392450","score":100,"title":"OK Computer","date":"1997-06-16","country":"GB","track-count":12,
               "artist-credit":[{"name":"Radiohead","artist":{"id":"a74b1b7f","name":"Radiohead"}}],
               "media":[{"format":"CD","disc-count":1,"track-count":12}]},
              {"id":"x2","score":71,"title":"OK Computer OKNOTOK 1997 2017","date":"2017","track-count":23,
               "artist-credit":[{"name":"Radiohead","joinphrase":" & "},{"name":"Friends"}],
               "media":[{"format":"CD","track-count":12},{"format":"CD","track-count":11}]}
            ]}
            """);

        var found = await Client(http).SearchAsync("Radiohead", "OK \"Computer\"");

        Assert.Equal(2, found.Count);
        Assert.Equal(("OK Computer", "Radiohead", 1997, 12, 1, "CD", "GB", 100), (found[0].Title, found[0].Artist, found[0].Year, found[0].TrackCount, found[0].DiscCount, found[0].Format, found[0].Country, found[0].Score));
        Assert.Equal("https://coverartarchive.org/release/b1392450/front-250", found[0].CoverUrl?.ToString());
        Assert.Equal(("Radiohead & Friends", 2, "2×CD"), (found[1].Artist, found[1].DiscCount, found[1].Format));

        var request = Assert.Single(http.Requests);
        Assert.Equal("/ws/2/release/", request.RequestUri!.AbsolutePath);
        Assert.Contains("release:\"OK \\\"Computer\\\"\" AND artist:\"Radiohead\"", Uri.UnescapeDataString(request.RequestUri.Query), StringComparison.Ordinal);
        Assert.Equal("MediaRenamer/1.0", request.Headers.UserAgent.ToString());
    }

    [Fact]
    public async Task Searches_a_song_and_lists_the_albums_it_is_on_with_its_track_number()
    {
        var http = new StubHttpHandler().Returns("""
            {"count":2,"recordings":[
              {"id":"c362ddbb","score":83,"title":"Say Something",
               "artist-credit":[{"name":"A Great Big World","joinphrase":" & "},{"name":"Christina Aguilera"}],
               "releases":[
                 {"id":"71791eae","title":"Is There Anybody Out There?","status":"Official","date":"2014-01-20","country":"XW","track-count":13,
                  "release-group":{"primary-type":"Album"},
                  "media":[{"position":1,"format":"Digital Media","track":[{"number":"13","title":"Say Something"}],"track-count":13,"track-offset":12}]},
                 {"id":"953b044f","title":"Now That’s What I Call Music! 87","status":"Official","date":"2014-04-07","track-count":46,
                  "artist-credit":[{"name":"Various Artists"}],
                  "release-group":{"primary-type":"Album","secondary-types":["Compilation"]},
                  "media":[{"position":2,"format":"CD","track":[{"number":"7","title":"Say Something"}],"track-count":23,"track-offset":6}]},
                 {"id":"67b63dfe","title":"Promo Only","status":"Promotion","release-group":{"primary-type":"Album"},"media":[]}]}]}
            """);

        http.Returns("""{"count":0,"recordings":[]}""");

        var found = await Client(http).SearchTracksAsync("A Great Big World", "Say Something");

        Assert.Equal(2, found.Count); // The promo lists no track.
        var album = found[0];
        Assert.Equal(("Is There Anybody Out There?", "A Great Big World & Christina Aguilera", 2014, ReleaseKind.Album, true), (album.Title, album.Artist, album.Year, album.Kind, album.IsOfficial));
        Assert.Equal(new ReleaseTrack(1, 13, "Say Something", "A Great Big World & Christina Aguilera"), album.Track);
        Assert.Equal((ReleaseKind.Compilation, "Various Artists", 2, 7), (found[1].Kind, found[1].Artist, found[1].Track?.Disc, found[1].Track?.Number));
        Assert.Contains("recording:\"Say Something\" AND artist:\"A Great Big World\" AND status:official", Uri.UnescapeDataString(http.Requests[0].RequestUri!.Query), StringComparison.Ordinal);
        Assert.DoesNotContain("status:", Uri.UnescapeDataString(http.Requests[1].RequestUri!.Query), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_song_found_by_both_searches_is_listed_once()
    {
        const string Answer = """
            {"recordings":[{"id":"r","score":100,"title":"Airbag","artist-credit":[{"name":"Radiohead"}],
              "releases":[{"id":"ok","title":"OK Computer","status":"Official","release-group":{"primary-type":"Album"},
                "media":[{"position":1,"track":[{"title":"Airbag"}],"track-offset":0}]}]}]}
            """;
        var http = new StubHttpHandler().Returns(Answer).Returns(Answer);

        var found = await Client(http).SearchTracksAsync("Radiohead", "Airbag");

        Assert.Equal(("OK Computer", 1), (Assert.Single(found).Title, found[0].Track?.Number));
    }

    [Fact]
    public async Task Loads_an_album_with_its_discs_and_tracks()
    {
        var http = new StubHttpHandler().Returns("""
            {"id":"r1","title":"Summer Hits 2001","date":"2001-06","artist-credit":[{"name":"Various Artists"}],
             "media":[
               {"position":2,"format":"CD","tracks":[{"position":1,"number":"1","title":"Kelly Watch the Stars","artist-credit":[{"name":"Air"}]}]},
               {"position":1,"format":"CD","tracks":[
                 {"position":2,"number":"2","title":"Porcelain","length":241066,"artist-credit":[{"name":"Moby"}]},
                 {"position":1,"number":"1","title":" Digital Love ","artist-credit":[{"name":"Daft Punk"}]}]}
             ]}
            """);

        var album = await Client(http).GetAsync("r1");

        Assert.Equal(("Summer Hits 2001", "Various Artists", 2001, 2), (album.Title, album.Artist, album.Year, album.DiscCount));
        Assert.Equal(
            [(1, 2, "Porcelain", "Moby"), (1, 1, "Digital Love", "Daft Punk"), (2, 1, "Kelly Watch the Stars", "Air")],
            album.Tracks.Select(t => (t.Disc, t.Number, t.Title, t.Artist)));
        Assert.Equal([TimeSpan.FromMilliseconds(241066), null, null], album.Tracks.Select(t => t.Length));
        Assert.Contains("inc=recordings+artist-credits", http.Requests[0].RequestUri!.Query, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_album_without_tracks_is_not_found()
    {
        var http = new StubHttpHandler().Returns("""{"id":"r1","title":"Empty","media":[]}""");

        var error = await Assert.ThrowsAsync<MetadataException>(() => Client(http).GetAsync("r1"));

        Assert.Equal(MetadataErrorKind.NotFound, error.Kind);
    }
}
