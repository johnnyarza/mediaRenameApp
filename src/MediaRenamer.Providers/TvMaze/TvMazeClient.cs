using System.Globalization;
using System.Net.Http.Headers;
using MediaRenamer.Core.Matching;
using MediaRenamer.Core.Metadata;
using MediaRenamer.Providers.Caching;
using MediaRenamer.Providers.Sources;

namespace MediaRenamer.Providers.TvMaze;

/// <summary>
/// TVmaze (no key needed): TV shows with their TheTVDB and IMDb ids, which find the show on TMDB; and, for a show TMDB
/// doesn't have, its episode list, so the files can still be named.
/// </summary>
/// <remarks>TVmaze allows 20 requests every 10 seconds; it lists no movies.</remarks>
public sealed class TvMazeClient : IEpisodeSource
{
    /// <summary>Base address to give the <see cref="HttpClient"/>.</summary>
    public static readonly Uri DefaultBaseAddress = new("https://api.tvmaze.com/");

    private readonly SourceHttp _http;

    /// <param name="http">An HttpClient whose BaseAddress is <see cref="DefaultBaseAddress"/>.</param>
    public TvMazeClient(HttpClient http, IResponseCache cache, TimeProvider timeProvider, TimeSpan? retryDelay = null) =>
        _http = new SourceHttp(Name, http, cache, new RequestPacer(20, TimeSpan.FromSeconds(10), timeProvider), retryDelay ?? TimeSpan.FromSeconds(2));

    public string Name => "TVmaze";

    public bool IsForAnime => false;

    public async Task<IReadOnlyList<OtherListing>> SearchAsync(string title, MatchKind kind, CancellationToken cancellationToken = default)
    {
        if (kind != MatchKind.Show || string.IsNullOrWhiteSpace(title))
        {
            return [];
        }

        var results = await GetAsync<List<TvMazeSearchResult>>($"search/shows?q={Uri.EscapeDataString(title.Trim())}", cancellationToken);
        return [.. results
            .Select(r => r.Show)
            .OfType<TvMazeShow>()
            .Where(s => !string.IsNullOrWhiteSpace(s.Name))
            .Select(s => new OtherListing(s.Id, [s.Name!.Trim()], YearOf(s.Premiered), ImdbOf(s), s.Externals?.Thetvdb))];
    }

    /// <summary>The show with its seasons, tagged for its folder with its TheTVDB id (or else its IMDb id).</summary>
    public async Task<ShowDetails> GetShowAsync(int showId, CancellationToken cancellationToken = default)
    {
        var show = await GetWithEpisodesAsync(showId, cancellationToken);
        var folderId = show.Externals?.Thetvdb is { } tvdb ? FolderId.Tvdb(tvdb)
            : ImdbOf(show) is { } imdb ? FolderId.Imdb(imdb)
            : throw new MetadataException(MetadataErrorKind.NotFound, "TVmaze has no TheTVDB or IMDb id for this show, so Jellyfin couldn't match its folder.");

        var seasons = Regular(show)
            .GroupBy(e => e.Season)
            .OrderBy(g => g.Key)
            .Select(g => new SeasonSummary(g.Key, $"Season {g.Key}", g.Count(), g.Select(e => DateOf(e.Airdate)).Min()))
            .ToList();

        var poster = Uri.TryCreate(show.Image?.Medium, UriKind.Absolute, out var url) ? url : null;
        return new ShowDetails(show.Id, show.Name?.Trim() ?? "Unknown", YearOf(show.Premiered), null, seasons, poster)
        {
            Source = Name,
            OtherFolderId = folderId,
            Status = show.Status switch
            {
                "Running" => "Returning Series",
                "To Be Determined" or "In Development" => "In Production",
                var status => status,
            },
            IsAnime = show.Genres?.Contains("Anime", StringComparer.OrdinalIgnoreCase) == true,
        };
    }

    public async Task<SeasonDetails> GetSeasonAsync(int showId, int seasonNumber, CancellationToken cancellationToken = default)
    {
        var show = await GetWithEpisodesAsync(showId, cancellationToken);
        var episodes = Regular(show)
            .Where(e => e.Season == seasonNumber)
            .OrderBy(e => e.Number)
            .Select(e => new EpisodeInfo(e.Season, e.Number!.Value, string.IsNullOrWhiteSpace(e.Name) ? $"Episode {e.Number}" : e.Name.Trim(), DateOf(e.Airdate)))
            .ToList();
        return new SeasonDetails(showId, seasonNumber, $"Season {seasonNumber}", episodes);
    }

    /// <summary>The show and all its episodes in one request (cached, so each season reads the same answer).</summary>
    private Task<TvMazeShow> GetWithEpisodesAsync(int showId, CancellationToken cancellationToken) =>
        GetAsync<TvMazeShow>($"shows/{showId}?embed=episodes", cancellationToken);

    /// <summary>Episodes with a number; TVmaze's specials have none, and the app names specials only from TMDB.</summary>
    private static IEnumerable<TvMazeEpisode> Regular(TvMazeShow show) =>
        (show.Embedded?.Episodes ?? []).Where(e => e.Number is not null && e.Season > 0);

    private Task<T> GetAsync<T>(string url, CancellationToken cancellationToken)
        where T : class =>
        _http.SendAsync<T>($"tvmaze/{url}", () =>
        {
            var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            return request;
        }, cancellationToken);

    private static string? ImdbOf(TvMazeShow show) =>
        string.IsNullOrWhiteSpace(show.Externals?.Imdb) ? null : show.Externals.Imdb.Trim();

    private static DateOnly? DateOf(string? date) =>
        DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;

    private static int? YearOf(string? date) => DateOf(date)?.Year;
}
