using MediaRenamer.Core.Matching;
using MediaRenamer.Core.Metadata;
using static MediaRenamer.Core.Tests.Matching.FakeSearchProvider;

namespace MediaRenamer.Core.Tests.Matching;

/// <summary>Finding the TMDB entry through TVmaze, AniList or another spelling, for names from the real-names lists.</summary>
public class OtherSourceMatcherTests
{
    private readonly FakeSearchProvider _tmdb = new();
    private readonly FakeOtherSource _tvMaze = new("TVmaze", isForAnime: false);
    private readonly FakeOtherSource _aniList = new("AniList", isForAnime: true);

    private OtherSourceMatcher Matcher => new(_tmdb, [_tvMaze, _aniList]);

    [Fact]
    public async Task Finds_a_show_by_the_TheTVDB_id_TVmaze_gives()
    {
        _tvMaze.Listings["Show:Dexter Resurrection"] = [new(1, ["Dexter: Resurrection"], 2025, "tt33043892", 452595)];
        _tmdb.ById["tvdb:452595"] = Show(259909, "Dexter: Resurrection", 2025);

        var found = await Matcher.FindShowAsync("Dexter Resurrection", null, animeFirst: false);

        Assert.Equal(259909, found?.Match.Id);
        Assert.Equal("TVmaze", found?.Source);
        Assert.Empty(_aniList.Asked);
    }

    [Fact]
    public async Task Finds_an_anime_by_the_English_title_AniList_gives()
    {
        const string Romaji = "Saijaku Tamer wa Gomi Hiroi no Tabi wo Hajimemashita";
        _aniList.Listings[$"Show:{Romaji}"] =
        [
            new(1, ["The Weakest Tamer Began a Journey to Pick Up Trash", "Saijaku Tamer wa Gomi Hiroi no Tabi wo Hajimemashita.", "最弱テイマーはゴミ拾いの旅を始めました。"], 2024, null, null),
            new(1, ["Saijaku Tamer wa Gomi Hiroi no Tabi wo Hajimemashita. 2nd Season"], null, null, null),
        ];
        _tmdb.Shows["The Weakest Tamer Began a Journey to Pick Up Trash"] =
        [
            Show(240411, "The Weakest Tamer Began a Journey to Pick Up Trash", 2024, "最弱テイマーはゴミ拾いの旅を始めました。"),
        ];

        var found = await Matcher.FindShowAsync(Romaji, null, animeFirst: true);

        Assert.Equal(240411, found?.Match.Id);
        Assert.Equal("AniList", found?.Source);
        Assert.Empty(_tvMaze.Asked);
    }

    [Fact]
    public async Task An_AniList_sequel_TMDB_keeps_as_a_season_is_found_through_the_entries_it_continues()
    {
        const string Title = "Bleach Sennen Kessen-hen Ketsubetsu-tan";
        var aniList = new FakePrequelSource("AniList");
        aniList.Listings[$"Show:{Title}"] =
        [
            new(159322, ["BLEACH: Thousand-Year Blood War - The Separation", "BLEACH: Sennen Kessen-hen - Ketsubetsu-tan"], 2023, null, null)
            {
                StartDate = new DateOnly(2023, 7, 8),
            },
        ];
        aniList.Prequels[159322] = new(116674, ["BLEACH: Thousand-Year Blood War", "BLEACH: Sennen Kessen-hen"], 2022, null, null);
        aniList.Prequels[116674] = new(269, ["BLEACH"], 2004, null, null);
        _tmdb.Shows["BLEACH"] = [Show(30984, "Bleach", 2004)];
        _tmdb.Details[30984] = ShowPartTests.Bleach;
        _tmdb.Seasons[(30984, 2)] = ShowPartTests.BloodWar;

        var found = await new OtherSourceMatcher(_tmdb, [_tvMaze, aniList]).FindShowAsync(Title, null, animeFirst: true);

        Assert.Equal(30984, found?.Match.Id);
        Assert.Equal(new ShowPart(2, 14, "BLEACH: Thousand-Year Blood War - The Separation", "AniList"), found?.Part);
        Assert.Equal(["prequel:159322", "prequel:116674"], aniList.Asked.Where(a => a.StartsWith("prequel:", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task An_AniList_pick_with_no_entry_before_it_on_TMDB_is_not_found()
    {
        var aniList = new FakePrequelSource("AniList");
        var listing = new OtherListing(5, ["Only on AniList"], 2022, null, null) { StartDate = new DateOnly(2022, 1, 1) };
        aniList.Prequels[5] = new(4, ["Also only on AniList"], 2021, null, null);

        Assert.Null(await new OtherSourceMatcher(_tmdb, [aniList]).ResolveShowAsync(aniList, listing));
        Assert.Contains("prequel:4", aniList.Asked);
    }

    [Fact]
    public async Task Skips_listings_whose_name_is_not_the_files_title()
    {
        _tvMaze.Listings["Show:Dexter Resurrection"] = [new(1, ["Dexter: New Blood"], 2021, null, 403245)];
        _tmdb.ById["tvdb:403245"] = Show(131927, "Dexter: New Blood", 2021);

        Assert.Null(await Matcher.FindShowAsync("Dexter Resurrection", null, animeFirst: false));
        Assert.DoesNotContain(_tmdb.Asked, a => a.StartsWith("find:", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Skips_a_listing_from_another_year()
    {
        _tvMaze.Listings["Show:Doctor Who"] = [new(1, ["Doctor Who"], 1963, null, 76107)];
        _tmdb.ById["tvdb:76107"] = Show(121, "Doctor Who", 1963);

        Assert.Null(await Matcher.FindShowAsync("Doctor Who", 2005, animeFirst: false));
    }

    [Fact]
    public async Task Takes_no_listing_when_the_source_has_two_with_the_name()
    {
        _tvMaze.Listings["Show:Doctor Who"] = [new(1, ["Doctor Who"], 2005, null, 78804), new(1, ["Doctor Who"], 1963, null, 76107)];
        _tmdb.ById["tvdb:78804"] = Show(57243, "Doctor Who", 2005);

        Assert.Null(await Matcher.FindShowAsync("Doctor Who", null, animeFirst: false));
        Assert.DoesNotContain(_tmdb.Asked, a => a.StartsWith("find:", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Takes_no_TMDB_result_when_two_have_the_name()
    {
        _aniList.Listings["Show:Zombie Sagashitemasu"] = [new(1, ["I'm Looking for a Zombie", "Zombie Sagashitemasu"], null, null, null)];
        _tmdb.Shows["I'm Looking for a Zombie"] = [Show(1, "I'm Looking for a Zombie", 2020), Show(2, "I'm Looking for a Zombie", 2023)];

        Assert.Null(await Matcher.FindShowAsync("Zombie Sagashitemasu", null, animeFirst: true));
    }

    [Fact]
    public async Task A_source_that_fails_is_skipped()
    {
        var failing = new FakeOtherSource("TVmaze", isForAnime: false) { Fails = true };
        _aniList.Listings["Show:Dexter Resurrection"] = [new(1, ["Dexter Resurrection"], null, null, null)];
        _tmdb.Shows["Dexter Resurrection"] = [];

        var matcher = new OtherSourceMatcher(_tmdb, [failing, _aniList]);

        Assert.Null(await matcher.FindShowAsync("Dexter Resurrection", null, animeFirst: false));
        Assert.Single(failing.Asked);
        Assert.Single(_aniList.Asked);
    }

    [Fact]
    public async Task Finds_a_movie_without_the_year_the_file_got_wrong()
    {
        _tmdb.Movies["Over the Moon"] = [Movie(560050, "Over the Moon", 2020), Movie(9, "Over the Moon", 1939)];

        var found = await Matcher.FindMovieAsync("Over the Moon", 2021);

        Assert.Equal(560050, found?.Match.Id);
        Assert.Null(found?.Source);
    }

    [Fact]
    public async Task Finds_a_movie_written_with_and_instead_of_the_ampersand()
    {
        _tmdb.Movies["Fast and Furious"] = [Movie(13804, "Fast & Furious", 2009)];

        var found = await Matcher.FindMovieAsync("Fast & Furious", 2009);

        Assert.Equal(13804, found?.Match.Id);
    }

    [Fact]
    public async Task Finds_an_anime_movie_by_its_AniList_English_title()
    {
        const string Romaji = "Kono Subarashii Sekai ni Shukufuku wo!- Kurenai Densetsu";
        _aniList.Listings[$"Movie:{Romaji}"] =
        [
            new(1, ["KONOSUBA -God's blessing on this wonderful world!- Legend of Crimson", "Kono Subarashii Sekai ni Shukufuku wo! Kurenai Densetsu", "Konosuba Movie"], 2019, null, null),
        ];
        _tmdb.Movies["KONOSUBA -God's blessing on this wonderful world!- Legend of Crimson"] =
        [
            Movie(532067, "KONOSUBA – God's blessing on this wonderful world! Legend of Crimson", 2019),
        ];

        var found = await Matcher.FindMovieAsync(Romaji, null);

        Assert.Equal(532067, found?.Match.Id);
        Assert.Equal("AniList", found?.Source);
    }

    [Fact]
    public async Task Uses_the_TVmaze_show_when_TMDB_has_nothing_at_all()
    {
        var tvMaze = new FakeEpisodeSource("TVmaze");
        tvMaze.Listings["Show:Dexter Resurrection"] = [new(78665, ["Dexter: Resurrection"], 2025, "tt33043892", 452595)];
        var matcher = new OtherSourceMatcher(_tmdb, [tvMaze, _aniList]);

        var found = await matcher.FindShowAsync("Dexter Resurrection", null, animeFirst: false, outsideTmdb: true);

        Assert.NotNull(found);
        Assert.False(found.OnTmdb);
        Assert.Equal(78665, found.Match.Id);
        Assert.Equal("TVmaze", found.Source);
    }

    [Fact]
    public async Task Never_leaves_TMDB_when_its_search_had_a_result()
    {
        var tvMaze = new FakeEpisodeSource("TVmaze");
        tvMaze.Listings["Show:Dexter Resurrection"] = [new(78665, ["Dexter: Resurrection"], 2025, "tt33043892", 452595)];

        Assert.Null(await new OtherSourceMatcher(_tmdb, [tvMaze]).FindShowAsync("Dexter Resurrection", null, animeFirst: false));
    }

    [Fact]
    public async Task Never_uses_a_listing_without_an_id_Jellyfin_can_read()
    {
        var tvMaze = new FakeEpisodeSource("TVmaze");
        tvMaze.Listings["Show:Dexter Resurrection"] = [new(78665, ["Dexter: Resurrection"], 2025, null, null)];

        Assert.Null(await new OtherSourceMatcher(_tmdb, [tvMaze]).FindShowAsync("Dexter Resurrection", null, animeFirst: false, outsideTmdb: true));
    }

    [Fact]
    public async Task A_picked_AniList_show_is_found_on_TMDB_by_its_English_title()
    {
        OtherListing listing = new(156891, ["The Weakest Tamer Began a Journey to Pick Up Trash", "Saijaku Tamer wa Gomi Hiroi no Tabi wo Hajimemashita."], 2024, null, null);
        _tmdb.Shows["The Weakest Tamer Began a Journey to Pick Up Trash"] = [Show(240411, "The Weakest Tamer Began a Journey to Pick Up Trash", 2024)];

        var found = await Matcher.ResolveShowAsync(_aniList, listing);

        Assert.Equal(240411, found?.Match.Id);
        Assert.True(found?.OnTmdb);
    }

    [Fact]
    public async Task A_picked_TVmaze_show_TMDB_does_not_have_is_used_from_TVmaze_but_an_AniList_one_is_not()
    {
        var tvMaze = new FakeEpisodeSource("TVmaze");
        var matcher = new OtherSourceMatcher(_tmdb, [tvMaze, _aniList]);

        var fromTvMaze = await matcher.ResolveShowAsync(tvMaze, new(78665, ["Dexter: Resurrection"], 2025, "tt33043892", 452595));
        var fromAniList = await matcher.ResolveShowAsync(_aniList, new(1, ["Zombie Sagashitemasu"], null, null, null));

        Assert.False(fromTvMaze?.OnTmdb);
        Assert.Equal(78665, fromTvMaze?.Match.Id);
        Assert.Null(fromAniList);
    }

    [Fact]
    public async Task A_picked_AniList_movie_is_found_on_TMDB()
    {
        OtherListing listing = new(102976, ["KONOSUBA -God's blessing on this wonderful world!- Legend of Crimson"], 2019, null, null);
        _tmdb.Movies["KONOSUBA -God's blessing on this wonderful world!- Legend of Crimson"] =
            [Movie(532067, "KONOSUBA – God's blessing on this wonderful world! Legend of Crimson", 2019)];

        Assert.Equal(532067, (await Matcher.ResolveMovieAsync(_aniList, listing))?.Match.Id);
    }
}
