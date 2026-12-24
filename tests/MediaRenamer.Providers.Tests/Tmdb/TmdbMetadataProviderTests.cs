using MediaRenamer.Core.Metadata;
using MediaRenamer.Providers.Tests.TestHelpers;
using MediaRenamer.Providers.Tmdb;

namespace MediaRenamer.Providers.Tests.Tmdb;

/// <summary>How TMDB's answers become the app's records. The JSON is trimmed from real TMDB responses.</summary>
public class TmdbMetadataProviderTests
{
    [Fact]
    public async Task Searches_shows_and_reads_the_results()
    {
        var http = new StubHttpHandler().Returns("""
            {"page":1,"results":[
              {"id":95396,"name":"Severance","original_name":"Severance","first_air_date":"2022-02-17",
               "overview":"Mark leads a team of office workers...","poster_path":"/abc.jpg","popularity":120.5},
              {"id":1,"name":"Severance Pay","original_name":"Severance Pay","first_air_date":"",
               "overview":"","poster_path":null}
            ],"total_pages":1,"total_results":2}
            """);

        var results = await new TmdbMetadataProvider(TmdbTestClient.Create(http)).SearchShowsAsync(" Severance ", 2022);

        Assert.Equal(2, results.Count);
        var first = results[0];
        Assert.Equal(95396, first.Id);
        Assert.Equal("Severance", first.Name);
        Assert.Equal(2022, first.Year);
        Assert.Equal(new Uri("https://image.tmdb.org/t/p/w185/abc.jpg"), first.PosterUrl);
        Assert.Null(results[1].Year);
        Assert.Null(results[1].Overview);
        Assert.Null(results[1].PosterUrl);

        var query = Uri.UnescapeDataString(http.Requests[0].RequestUri!.Query);
        Assert.Equal("/3/search/tv", http.Requests[0].RequestUri!.AbsolutePath);
        Assert.Contains("query=Severance&", query);
        Assert.Contains("first_air_date_year=2022", query);
    }

    [Fact]
    public async Task Leaves_the_year_out_of_the_search_when_unknown()
    {
        var http = new StubHttpHandler().Returns("""{"results":[]}""");

        await new TmdbMetadataProvider(TmdbTestClient.Create(http)).SearchShowsAsync("Show", null);

        Assert.DoesNotContain("first_air_date_year", http.Requests[0].RequestUri!.Query);
    }

    [Fact]
    public async Task Reads_a_show_with_its_seasons_in_order()
    {
        var http = new StubHttpHandler().Returns("""
            {"id":95396,"name":"Severance","original_name":"Severance","first_air_date":"2022-02-17","status":"Returning Series",
             "next_episode_to_air":{"season_number":3,"episode_number":1,"name":"TBA","air_date":"2027-01-15"},
             "poster_path":"/sev.jpg","number_of_seasons":2,"seasons":[
               {"season_number":2,"name":"Season 2","episode_count":10,"air_date":"2025-01-17"},
               {"season_number":0,"name":"Specials","episode_count":3,"air_date":null},
               {"season_number":1,"name":"Season 1","episode_count":9,"air_date":"2022-02-17"}
             ]}
            """);

        var show = await new TmdbMetadataProvider(TmdbTestClient.Create(http)).GetShowAsync(95396);

        Assert.Equal("Severance", show.Name);
        Assert.Equal(2022, show.Year);
        Assert.Equal(new[] { 0, 1, 2 }, show.Seasons.Select(s => s.Number));
        Assert.Equal(9, show.Seasons[1].EpisodeCount);
        Assert.Equal(new DateOnly(2025, 1, 17), show.Seasons[2].AirDate);
        Assert.Null(show.Seasons[0].AirDate);
        Assert.Equal(new Uri("https://image.tmdb.org/t/p/w185/sev.jpg"), show.PosterUrl);
        Assert.Equal(2, show.SeasonCount);
        Assert.Equal(19, show.EpisodeCount);
        Assert.Equal("Returning Series", show.Status);
        Assert.False(show.HasEnded);
        Assert.Equal(new DateOnly(2027, 1, 15), show.NextEpisodeAirDate);
        Assert.Equal("/3/tv/95396", http.Requests[0].RequestUri!.AbsolutePath);
    }

    [Theory]
    [InlineData("""[{"id":16,"name":"Animation"},{"id":35,"name":"Comedy"}]""", "ja", """["JP"]""", true, true)]
    [InlineData("""[{"id":16,"name":"Animation"}]""", "en", """["JP"]""", true, true)]
    [InlineData("""[{"id":16,"name":"Animation"}]""", "en", """["US"]""", false, false)]
    [InlineData("""[{"id":18,"name":"Drama"}]""", "ja", """["JP"]""", false, false)]
    [InlineData("""[{"id":16,"name":"Animation"}]""", "zh", """["CN"]""", false, true)]
    [InlineData("""[{"id":16,"name":"Animation"}]""", "ko", """["KR"]""", false, true)]
    [InlineData("""[{"id":18,"name":"Drama"}]""", "zh", """["CN"]""", false, false)]
    public async Task Knows_japanese_animation_as_anime(string genres, string language, string countries, bool anime, bool eastAsian)
    {
        var http = new StubHttpHandler().Returns($$"""
            {"id":120089,"name":"SPY x FAMILY","first_air_date":"2022-04-09","seasons":[],
             "genres":{{genres}},"original_language":"{{language}}","origin_country":{{countries}}}
            """);

        var show = await new TmdbMetadataProvider(TmdbTestClient.Create(http)).GetShowAsync(120089);

        Assert.Equal(anime, show.IsAnime);
        Assert.Equal(eastAsian, show.IsEastAsianAnimation);
    }

    [Fact]
    public async Task Reads_a_season_with_its_episodes()
    {
        var http = new StubHttpHandler().Returns("""
            {"id":123,"season_number":1,"name":"Season 1","episodes":[
              {"season_number":1,"episode_number":2,"name":"Half Loop","air_date":"2022-02-18"},
              {"season_number":1,"episode_number":1,"name":"Good News About Hell","air_date":"2022-02-18"},
              {"season_number":1,"episode_number":3,"name":"","air_date":""}
            ]}
            """);

        var season = await new TmdbMetadataProvider(TmdbTestClient.Create(http)).GetSeasonAsync(95396, 1);

        Assert.Equal(95396, season.ShowId);
        Assert.Equal(1, season.Number);
        Assert.Equal(new[] { 1, 2, 3 }, season.Episodes.Select(e => e.Number));
        Assert.Equal("Good News About Hell", season.Episodes[0].Title);
        Assert.Equal(new DateOnly(2022, 2, 18), season.Episodes[0].AirDate);
        Assert.Equal("Episode 3", season.Episodes[2].Title);
        Assert.Null(season.Episodes[2].AirDate);
        Assert.Equal("/3/tv/95396/season/1", http.Requests[0].RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task Searches_movies_and_reads_the_results()
    {
        var http = new StubHttpHandler().Returns("""
            {"results":[{"id":27205,"title":"Inception","original_title":"Inception","release_date":"2010-07-15",
                         "overview":"Cobb, a skilled thief...","poster_path":"/inception.jpg"}]}
            """);

        var results = await new TmdbMetadataProvider(TmdbTestClient.Create(http)).SearchMoviesAsync("Inception", 2010);

        var movie = Assert.Single(results);
        Assert.Equal(27205, movie.Id);
        Assert.Equal("Inception", movie.Title);
        Assert.Equal(2010, movie.Year);
        Assert.Equal("/3/search/movie", http.Requests[0].RequestUri!.AbsolutePath);
        Assert.Contains("year=2010", http.Requests[0].RequestUri!.Query);
    }

    [Fact]
    public async Task Reads_one_movie()
    {
        var http = new StubHttpHandler().Returns("""
            {"id":603,"title":"The Matrix","original_title":"The Matrix","release_date":"1999-03-31","runtime":136}
            """);

        var movie = await new TmdbMetadataProvider(TmdbTestClient.Create(http)).GetMovieAsync(603);

        Assert.Equal("The Matrix", movie.Title);
        Assert.Equal(1999, movie.Year);
        Assert.Equal("/3/movie/603", http.Requests[0].RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task Finds_a_show_by_its_TheTVDB_id()
    {
        var http = new StubHttpHandler().Returns("""
            {"movie_results":[],"person_results":[],"tv_results":[
              {"id":259909,"name":"Dexter: Resurrection","original_name":"Dexter: Resurrection","first_air_date":"2025-07-11","overview":"","poster_path":null}
            ],"tv_episode_results":[],"tv_season_results":[]}
            """);

        var show = await new TmdbMetadataProvider(TmdbTestClient.Create(http)).FindShowByIdAsync("tt33043892", 452595);

        Assert.Equal(259909, show?.Id);
        Assert.Equal(2025, show?.Year);
        Assert.Single(http.Requests);
        Assert.Equal("/3/find/452595", http.Requests[0].RequestUri!.AbsolutePath);
        Assert.Contains("external_source=tvdb_id", http.Requests[0].RequestUri!.Query, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Tries_the_IMDb_id_when_TheTVDB_id_finds_nothing()
    {
        var http = new StubHttpHandler()
            .Returns("""{"movie_results":[],"tv_results":[]}""")
            .Returns("""{"movie_results":[],"tv_results":[]}""");

        Assert.Null(await new TmdbMetadataProvider(TmdbTestClient.Create(http)).FindShowByIdAsync("tt33043892", 452595));
        Assert.Equal("/3/find/tt33043892", http.Requests[1].RequestUri!.AbsolutePath);
        Assert.Contains("external_source=imdb_id", http.Requests[1].RequestUri!.Query, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Lists_a_shows_other_episode_orders_and_reads_one_in_its_order()
    {
        var http = new StubHttpHandler()
            .Returns("""
                {"id":30984,"results":[
                  {"id":"5f1a","name":"TVDB Order","type":7,"group_count":17,"episode_count":416,"description":""},
                  {"id":"","name":"broken","type":1,"group_count":1,"episode_count":1}
                ]}
                """)
            .Returns("""
                {"id":"5f1a","name":"TVDB Order","type":7,"groups":[
                  {"id":"b","name":"Season 17","order":17,"episodes":[
                    {"episode_number":2,"season_number":2,"order":1,"name":"Foundation Stones"},
                    {"episode_number":1,"season_number":2,"order":0,"name":"The Blood Warfare"}
                  ]},
                  {"id":"a","name":"Season 1","order":1,"episodes":[{"episode_number":1,"season_number":1,"order":0}]}
                ]}
                """);
        var provider = new TmdbMetadataProvider(TmdbTestClient.Create(http));

        var summary = Assert.Single(await provider.GetEpisodeGroupsAsync(30984));
        var order = await provider.GetEpisodeGroupAsync(summary.Id);

        Assert.Equal(new EpisodeGroupSummary("5f1a", "TVDB Order", 7, 17, 416), summary);
        Assert.Equal("/3/tv/30984/episode_groups", http.Requests[0].RequestUri!.AbsolutePath);
        Assert.Equal("/3/tv/episode_group/5f1a", http.Requests[1].RequestUri!.AbsolutePath);
        Assert.Equal(["Season 1", "Season 17"], order.Parts.Select(p => p.Name));
        Assert.Equal([(2, 1), (2, 2)], order.Parts[1].Episodes);
    }
}
