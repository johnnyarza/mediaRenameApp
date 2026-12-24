using System.Globalization;
using MediaRenamer.Core.Metadata;
using MediaRenamer.Providers.Tmdb.Dto;

namespace MediaRenamer.Providers.Tmdb;

/// <summary>TMDB as an <see cref="IMetadataProvider"/>: turns TMDB's answers into the app's own records.</summary>
public sealed class TmdbMetadataProvider(TmdbClient client) : IMetadataProvider
{
    private const int AnimationGenre = 16;

    /// <summary>Poster size used in the "Find the show" dialog and the matched-show panel (185 px wide).</summary>
    private const string PosterBaseUrl = "https://image.tmdb.org/t/p/w185";

    public string Name => "TMDB";

    public async Task<IReadOnlyList<ShowSummary>> SearchShowsAsync(string query, int? year, CancellationToken cancellationToken = default)
    {
        var page = await client.GetAsync<TmdbSearchPage<TmdbShowResult>>("search/tv", new Dictionary<string, string?>
        {
            ["query"] = query.Trim(),
            ["first_air_date_year"] = year?.ToString(CultureInfo.InvariantCulture),
            ["include_adult"] = "false",
        }, cancellationToken);

        return (page.Results ?? [])
            .Select(r => new ShowSummary(r.Id, NameOrUnknown(r.Name), YearOf(r.FirstAirDate), r.OriginalName, EmptyToNull(r.Overview), PosterUrl(r.PosterPath)))
            .ToList();
    }

    public async Task<ShowSummary?> FindShowByIdAsync(string? imdbId, int? tvdbId, CancellationToken cancellationToken = default)
    {
        var lookups = new List<(string Id, string Source)>();
        if (tvdbId is { } tvdb)
        {
            lookups.Add((tvdb.ToString(CultureInfo.InvariantCulture), "tvdb_id"));
        }

        if (!string.IsNullOrWhiteSpace(imdbId))
        {
            lookups.Add((imdbId.Trim(), "imdb_id"));
        }

        foreach (var (id, source) in lookups)
        {
            var found = await client.GetAsync<TmdbFindResult>($"find/{Uri.EscapeDataString(id)}",
                new Dictionary<string, string?> { ["external_source"] = source }, cancellationToken);
            if (found.TvResults?.FirstOrDefault() is { } r)
            {
                return new ShowSummary(r.Id, NameOrUnknown(r.Name), YearOf(r.FirstAirDate), r.OriginalName, EmptyToNull(r.Overview), PosterUrl(r.PosterPath));
            }
        }

        return null;
    }

    public async Task<ShowDetails> GetShowAsync(int showId, CancellationToken cancellationToken = default)
    {
        var show = await client.GetAsync<TmdbShow>($"tv/{showId}", NoQuery, cancellationToken);

        var seasons = (show.Seasons ?? [])
            .OrderBy(s => s.SeasonNumber)
            .Select(s => new SeasonSummary(s.SeasonNumber, NameOrUnknown(s.Name), s.EpisodeCount, DateOf(s.AirDate)))
            .ToList();

        return new ShowDetails(show.Id, NameOrUnknown(show.Name), YearOf(show.FirstAirDate), show.OriginalName, seasons, PosterUrl(show.PosterPath))
        {
            Status = EmptyToNull(show.Status),
            NextEpisodeAirDate = DateOf(show.NextEpisodeToAir?.AirDate),
            IsAnime = IsAnime(show),
            IsEastAsianAnimation = IsEastAsianAnimation(show),
        };
    }

    /// <summary>Japanese animation: TMDB's Animation genre, and Japanese as the language or Japan as the country.</summary>
    private static bool IsAnime(TmdbShow show) =>
        show.Genres?.Any(g => g.Id == AnimationGenre) == true
        && (string.Equals(show.OriginalLanguage, "ja", StringComparison.OrdinalIgnoreCase)
            || show.OriginCountry?.Contains("JP", StringComparer.OrdinalIgnoreCase) == true);

    private static readonly string[] EastAsianLanguages = ["ja", "zh", "cn", "ko"];
    private static readonly string[] EastAsianCountries = ["JP", "CN", "KR", "TW", "HK"];

    /// <summary>Animation from Japan, China, Korea or Taiwan, by TMDB's country or original language.</summary>
    private static bool IsEastAsianAnimation(TmdbShow show) =>
        show.Genres?.Any(g => g.Id == AnimationGenre) == true
        && (EastAsianLanguages.Contains(show.OriginalLanguage ?? "", StringComparer.OrdinalIgnoreCase)
            || show.OriginCountry?.Any(c => EastAsianCountries.Contains(c, StringComparer.OrdinalIgnoreCase)) == true);

    public async Task<SeasonDetails> GetSeasonAsync(int showId, int seasonNumber, CancellationToken cancellationToken = default)
    {
        var season = await client.GetAsync<TmdbSeason>($"tv/{showId}/season/{seasonNumber}", NoQuery, cancellationToken);

        var episodes = (season.Episodes ?? [])
            .OrderBy(e => e.EpisodeNumber)
            .Select(e => new EpisodeInfo(e.SeasonNumber, e.EpisodeNumber, EpisodeTitle(e), DateOf(e.AirDate)))
            .ToList();

        return new SeasonDetails(showId, season.SeasonNumber, NameOrUnknown(season.Name), episodes);
    }

    public async Task<IReadOnlyList<EpisodeGroupSummary>> GetEpisodeGroupsAsync(int showId, CancellationToken cancellationToken = default)
    {
        var list = await client.GetAsync<TmdbEpisodeGroupList>($"tv/{showId}/episode_groups", NoQuery, cancellationToken);
        return (list.Results ?? [])
            .Where(g => !string.IsNullOrEmpty(g.Id))
            .Select(g => new EpisodeGroupSummary(g.Id!, g.Name ?? string.Empty, g.Type, g.GroupCount, g.EpisodeCount))
            .ToList();
    }

    public async Task<EpisodeGroup> GetEpisodeGroupAsync(string groupId, CancellationToken cancellationToken = default)
    {
        var group = await client.GetAsync<TmdbEpisodeGroup>($"tv/episode_group/{Uri.EscapeDataString(groupId)}", NoQuery, cancellationToken);
        var parts = (group.Groups ?? [])
            .OrderBy(p => p.Order)
            .Select(p => new EpisodeGroupPart(
                p.Name ?? string.Empty,
                p.Order,
                [.. (p.Episodes ?? []).OrderBy(e => e.Order).Select(e => (e.SeasonNumber, e.EpisodeNumber))]))
            .ToList();
        return new EpisodeGroup(group.Id ?? groupId, group.Name ?? string.Empty, group.Type, parts);
    }

    public async Task<IReadOnlyList<MovieSummary>> SearchMoviesAsync(string query, int? year, CancellationToken cancellationToken = default)
    {
        var page = await client.GetAsync<TmdbSearchPage<TmdbMovie>>("search/movie", new Dictionary<string, string?>
        {
            ["query"] = query.Trim(),
            ["year"] = year?.ToString(CultureInfo.InvariantCulture),
            ["include_adult"] = "false",
        }, cancellationToken);

        return (page.Results ?? []).Select(ToMovie).ToList();
    }

    public async Task<MovieSummary> GetMovieAsync(int movieId, CancellationToken cancellationToken = default) =>
        ToMovie(await client.GetAsync<TmdbMovie>($"movie/{movieId}", NoQuery, cancellationToken));

    private static readonly IReadOnlyDictionary<string, string?> NoQuery = new Dictionary<string, string?>();

    private static MovieSummary ToMovie(TmdbMovie m) =>
        new(m.Id, NameOrUnknown(m.Title), YearOf(m.ReleaseDate), m.OriginalTitle, EmptyToNull(m.Overview), PosterUrl(m.PosterPath));

    /// <summary>TMDB leaves some future episodes unnamed; "Episode 5" keeps file names readable.</summary>
    private static string EpisodeTitle(TmdbEpisode e) =>
        string.IsNullOrWhiteSpace(e.Name) ? $"Episode {e.EpisodeNumber}" : e.Name.Trim();

    private static string NameOrUnknown(string? name) =>
        string.IsNullOrWhiteSpace(name) ? "Unknown" : name.Trim();

    private static string? EmptyToNull(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    /// <summary>TMDB dates are "yyyy-MM-dd", or an empty string when unknown.</summary>
    private static DateOnly? DateOf(string? date) =>
        DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var value) ? value : null;

    private static int? YearOf(string? date) => DateOf(date)?.Year;

    private static Uri? PosterUrl(string? path) =>
        string.IsNullOrEmpty(path) ? null : new Uri(PosterBaseUrl + path);
}
