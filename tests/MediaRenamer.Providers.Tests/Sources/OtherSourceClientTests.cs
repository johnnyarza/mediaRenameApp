using System.Net;
using MediaRenamer.Core.Matching;
using MediaRenamer.Core.Metadata;
using MediaRenamer.Providers.AniList;
using MediaRenamer.Providers.Tests.TestHelpers;
using MediaRenamer.Providers.TvMaze;

namespace MediaRenamer.Providers.Tests.Sources;

/// <summary>TVmaze and AniList answers, trimmed from real responses (December 2026).</summary>
public class OtherSourceClientTests
{
    private const string DexterAnswer = """
        [{"score":1.18,"show":{"id":78665,"url":"https://www.tvmaze.com/shows/78665/dexter-resurrection","name":"Dexter: Resurrection",
          "type":"Scripted","language":"English","premiered":"2025-07-11","ended":null,
          "externals":{"tvrage":null,"thetvdb":452595,"imdb":"tt33043892"}}}]
        """;

    private const string TamerAnswer = """
        {"data":{"Page":{"media":[
          {"id":156891,"format":"TV","title":{"romaji":"Saijaku Tamer wa Gomi Hiroi no Tabi wo Hajimemashita.",
           "english":"The Weakest Tamer Began a Journey to Pick Up Trash","native":"最弱テイマーはゴミ拾いの旅を始めました。"},
           "synonyms":["最弱魔物使開始了撿垃圾之旅。"],"startDate":{"year":2024}},
          {"id":203855,"format":"TV","title":{"romaji":"Saijaku Tamer wa Gomi Hiroi no Tabi wo Hajimemashita. 2nd Season","english":null,
           "native":"最弱テイマーはゴミ拾いの旅を始めました。第2期"},"synonyms":[],"startDate":{"year":null}}]}}}
        """;

    private static TvMazeClient TvMaze(StubHttpHandler http, InMemoryResponseCache? cache = null) =>
        new(new HttpClient(http) { BaseAddress = TvMazeClient.DefaultBaseAddress }, cache ?? new(), TimeProvider.System, TimeSpan.Zero);

    private static AniListClient AniList(StubHttpHandler http) =>
        new(new HttpClient(http), new InMemoryResponseCache(), TimeProvider.System, TimeSpan.Zero);

    [Fact]
    public async Task TVmaze_gives_the_show_with_its_ids()
    {
        var http = new StubHttpHandler().Returns(DexterAnswer);

        var listing = Assert.Single(await TvMaze(http).SearchAsync(" Dexter Resurrection ", MatchKind.Show));

        Assert.Equal(["Dexter: Resurrection"], listing.Titles);
        Assert.Equal(2025, listing.Year);
        Assert.Equal(452595, listing.TvdbId);
        Assert.Equal("tt33043892", listing.ImdbId);
        Assert.Equal("https://api.tvmaze.com/search/shows?q=Dexter%20Resurrection", http.Requests[0].RequestUri!.AbsoluteUri);
    }

    [Fact]
    public async Task TVmaze_answers_come_from_the_cache_the_second_time()
    {
        var http = new StubHttpHandler().Returns(DexterAnswer);
        var client = TvMaze(http);

        await client.SearchAsync("Dexter Resurrection", MatchKind.Show);
        var again = await client.SearchAsync("Dexter Resurrection", MatchKind.Show);

        Assert.Single(again);
        Assert.Single(http.Requests);
    }

    [Fact]
    public async Task TVmaze_is_not_asked_for_movies()
    {
        var http = new StubHttpHandler();

        Assert.Empty(await TvMaze(http).SearchAsync("Over the Moon", MatchKind.Movie));
        Assert.Empty(http.Requests);
    }

    [Fact]
    public async Task A_busy_source_is_tried_once_more()
    {
        var http = new StubHttpHandler().Returns(HttpStatusCode.TooManyRequests).Returns(DexterAnswer);

        Assert.Single(await TvMaze(http).SearchAsync("Dexter Resurrection", MatchKind.Show));
        Assert.Equal(2, http.Requests.Count);
    }

    [Fact]
    public async Task A_source_that_cant_be_reached_throws_a_metadata_error()
    {
        var http = new StubHttpHandler().Fails().Fails();

        var error = await Assert.ThrowsAsync<MetadataException>(() => TvMaze(http).SearchAsync("Dexter Resurrection", MatchKind.Show));

        Assert.Equal(MetadataErrorKind.Unavailable, error.Kind);
        Assert.Contains("TVmaze", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AniList_gives_the_English_title_first()
    {
        var http = new StubHttpHandler().Returns(TamerAnswer);

        var listings = await AniList(http).SearchAsync("Saijaku Tamer wa Gomi Hiroi no Tabi wo Hajimemashita", MatchKind.Show);

        Assert.Equal(2, listings.Count);
        Assert.Equal("The Weakest Tamer Began a Journey to Pick Up Trash", listings[0].Titles[0]);
        Assert.Equal("Saijaku Tamer wa Gomi Hiroi no Tabi wo Hajimemashita.", listings[0].Titles[1]);
        Assert.Equal(2024, listings[0].Year);
        Assert.Null(listings[1].Year);
        Assert.Equal(HttpMethod.Post, http.Requests[0].Method);
        Assert.Equal(AniListClient.Endpoint, http.Requests[0].RequestUri);
    }

    [Fact]
    public async Task AniList_gives_the_start_date_and_the_entry_a_sequel_continues()
    {
        var http = new StubHttpHandler()
            .Returns("""
                {"data":{"Page":{"media":[{"id":159322,"format":"TV","episodes":13,
                  "title":{"romaji":"BLEACH: Sennen Kessen-hen - Ketsubetsu-tan","english":"BLEACH: Thousand-Year Blood War - The Separation","native":null},
                  "synonyms":[],"startDate":{"year":2023,"month":7,"day":8}}]}}}
                """)
            .Returns("""
                {"data":{"Media":{"id":159322,"relations":{"edges":[
                  {"relationType":"SOURCE","node":{"id":30115,"format":"MANGA","title":{"romaji":"BLEACH"},"startDate":{"year":2001}}},
                  {"relationType":"PREQUEL","node":{"id":4835,"format":"MOVIE","title":{"romaji":"BLEACH: Jigoku-hen"},"startDate":{"year":2010,"month":12,"day":4}}},
                  {"relationType":"PREQUEL","node":{"id":116674,"format":"TV","episodes":13,
                    "title":{"romaji":"BLEACH: Sennen Kessen-hen","english":"BLEACH: Thousand-Year Blood War"},"synonyms":[],
                    "startDate":{"year":2022,"month":10,"day":11}}},
                  {"relationType":"SEQUEL","node":{"id":169755,"format":"TV","title":{"romaji":"BLEACH: Sennen Kessen-hen - Soukoku-tan"},"startDate":{"year":2024}}}]}}}}
                """);
        var client = AniList(http);

        var listing = Assert.Single(await client.SearchAsync("Bleach Sennen Kessen-hen Ketsubetsu-tan", MatchKind.Show));
        var before = await client.GetPrequelAsync(listing.Id);

        Assert.Equal((new DateOnly(2023, 7, 8), 13), (listing.StartDate, listing.EpisodeCount));
        Assert.Equal((116674, "BLEACH: Thousand-Year Blood War", new DateOnly(2022, 10, 11)), (before?.Id, before?.Titles[0], before?.StartDate));
        Assert.Contains("\"id\":159322", http.Bodies[1]!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AniList_has_no_entry_before_a_first_season()
    {
        var http = new StubHttpHandler().Returns("""{"data":{"Media":{"id":269,"relations":{"edges":[{"relationType":"SEQUEL","node":{"id":116674,"format":"TV","title":{"romaji":"x"}}}]}}}}""");

        Assert.Null(await AniList(http).GetPrequelAsync(269));
    }

    [Fact]
    public async Task AniList_asks_for_movies_only_when_searching_a_movie()
    {
        var http = new StubHttpHandler().Returns("""{"data":{"Page":{"media":[]}}}""");

        await AniList(http).SearchAsync("Kono Subarashii Sekai ni Shukufuku wo!- Kurenai Densetsu", MatchKind.Movie);

        var body = http.Bodies[0]!;
        Assert.Contains("\"f\":[\"MOVIE\"]", body, StringComparison.Ordinal);
        Assert.Contains("Kurenai Densetsu", body, StringComparison.Ordinal);
    }

    private const string DexterWithEpisodes = """
        {"id":78665,"name":"Dexter: Resurrection","genres":["Drama","Crime","Mystery"],"status":"Running","premiered":"2025-07-11",
         "externals":{"tvrage":null,"thetvdb":452595,"imdb":"tt33043892"},
         "image":{"medium":"https://static.tvmaze.com/uploads/images/medium_portrait/649/1623432.jpg"},
         "_embedded":{"episodes":[
           {"id":3219795,"name":"A Beating Heart…","season":1,"number":1,"type":"regular","airdate":"2025-07-11"},
           {"id":3221095,"name":"Camera Shy","season":1,"number":2,"type":"regular","airdate":"2025-07-11"},
           {"id":3300001,"name":"Behind the Kill","season":1,"number":null,"type":"significant_special","airdate":"2025-08-01"},
           {"id":3791170,"name":"","season":2,"number":1,"type":"regular","airdate":""}]}}
        """;

    [Fact]
    public async Task TVmaze_gives_a_show_with_its_seasons_and_its_TheTVDB_folder_tag()
    {
        var http = new StubHttpHandler().Returns(DexterWithEpisodes);

        var show = await TvMaze(http).GetShowAsync(78665);

        Assert.Equal("Dexter: Resurrection", show.Name);
        Assert.Equal(2025, show.Year);
        Assert.Equal("TVmaze", show.Source);
        Assert.False(show.IsOnTmdb);
        Assert.Equal("[tvdbid-452595]", show.FolderId.Tag);
        Assert.Equal("Returning Series", show.Status);
        Assert.Equal([1, 2], show.Seasons.Select(s => s.Number));
        Assert.Equal(2, show.Seasons[0].EpisodeCount);
        Assert.Equal("https://api.tvmaze.com/shows/78665?embed=episodes", http.Requests[0].RequestUri!.AbsoluteUri);
    }

    [Fact]
    public async Task TVmaze_seasons_come_from_the_same_answer_without_specials()
    {
        var http = new StubHttpHandler().Returns(DexterWithEpisodes);
        var client = TvMaze(http);

        var first = await client.GetSeasonAsync(78665, 1);
        var second = await client.GetSeasonAsync(78665, 2);

        Assert.Equal(["A Beating Heart…", "Camera Shy"], first.Episodes.Select(e => e.Title));
        Assert.Equal(new DateOnly(2025, 7, 11), first.Episodes[0].AirDate);
        var unnamed = Assert.Single(second.Episodes);
        Assert.Equal("Episode 1", unnamed.Title);
        Assert.Null(unnamed.AirDate);
        Assert.Single(http.Requests);
    }

    [Fact]
    public async Task TVmaze_show_without_an_id_Jellyfin_reads_is_refused()
    {
        var http = new StubHttpHandler().Returns("""{"id":5,"name":"Local Show","externals":{"thetvdb":null,"imdb":null},"_embedded":{"episodes":[]}}""");

        var error = await Assert.ThrowsAsync<MetadataException>(() => TvMaze(http).GetShowAsync(5));

        Assert.Equal(MetadataErrorKind.NotFound, error.Kind);
    }
}
