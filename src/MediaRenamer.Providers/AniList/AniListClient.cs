using System.Net.Http.Headers;
using System.Net.Http.Json;
using MediaRenamer.Core.Matching;
using MediaRenamer.Core.Metadata;
using MediaRenamer.Providers.Caching;
using MediaRenamer.Providers.Sources;

namespace MediaRenamer.Providers.AniList;

/// <summary>
/// AniList (no key needed): anime under their romaji, English and native titles. A romaji name from the files
/// ("Saijaku Tamer wa…") gives the English title TMDB uses.
/// </summary>
/// <remarks>AniList allows 90 requests a minute, less when it is busy; the app stays at 30.</remarks>
public sealed class AniListClient : IOtherSource, IPrequelSource
{
    /// <summary>AniList's only address: every request is a GraphQL query sent here.</summary>
    public static readonly Uri Endpoint = new("https://graphql.anilist.co");

    private const string Fields = "id format title{romaji english native} synonyms startDate{year month day} episodes";

    private const string Query =
        "query($s:String,$f:[MediaFormat]){Page(perPage:5){media(search:$s,type:ANIME,format_in:$f){" + Fields + "}}}";

    private const string RelationsQuery =
        "query($id:Int){Media(id:$id,type:ANIME){id relations{edges{relationType node{" + Fields + "}}}}}";

    /// <summary>Formats of a season of a series: a prequel movie or OVA isn't one.</summary>
    private static readonly string[] SeriesFormats = ["TV", "TV_SHORT", "ONA"];

    private static readonly string[] ShowFormats = ["TV", "TV_SHORT", "ONA", "OVA", "SPECIAL"];
    private static readonly string[] MovieFormats = ["MOVIE"];

    private readonly SourceHttp _http;

    public AniListClient(HttpClient http, IResponseCache cache, TimeProvider timeProvider, TimeSpan? retryDelay = null) =>
        _http = new SourceHttp(Name, http, cache, new RequestPacer(30, TimeSpan.FromMinutes(1), timeProvider), retryDelay ?? TimeSpan.FromSeconds(2));

    public string Name => "AniList";

    public bool IsForAnime => true;

    public async Task<IReadOnlyList<OtherListing>> SearchAsync(string title, MatchKind kind, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return [];
        }

        title = title.Trim();
        var body = new { query = Query, variables = new { s = title, f = kind == MatchKind.Movie ? MovieFormats : ShowFormats } };
        // "v2": answers from before start dates and episode counts were asked for aren't used.
        var answer = await PostAsync($"anilist/v2/{kind}/{title}", body, cancellationToken);
        return [.. (answer.Data?.Page?.Media ?? []).Select(ToListing).Where(l => l.Titles.Count > 0)];
    }

    /// <summary>
    /// The series entry this one continues: its prequel, else its parent, as TV, TV short or web series. With several, the
    /// one that started last (the season right before).
    /// </summary>
    public async Task<OtherListing?> GetPrequelAsync(int id, CancellationToken cancellationToken = default)
    {
        var body = new { query = RelationsQuery, variables = new { id } };
        var answer = await PostAsync($"anilist/relations/{id}", body, cancellationToken);
        var edges = answer.Data?.Media?.Relations?.Edges ?? [];
        var before = Linked("PREQUEL") ?? Linked("PARENT");
        return before is null ? null : ToListing(before) is { Titles.Count: > 0 } listing ? listing : null;

        AniListMedia? Linked(string relation) => edges
            .Where(e => e.RelationType == relation && e.Node is { } n && SeriesFormats.Contains(n.Format) && n.Id != id)
            .Select(e => e.Node!)
            .OrderByDescending(n => n.StartDate?.Date ?? (n.StartDate?.Year is { } y ? new DateOnly(y, 1, 1) : DateOnly.MinValue))
            .FirstOrDefault();
    }

    private Task<AniListAnswer> PostAsync(string cacheKey, object body, CancellationToken cancellationToken) =>
        _http.SendAsync<AniListAnswer>(cacheKey, () =>
        {
            var request = new HttpRequestMessage(HttpMethod.Post, Endpoint) { Content = JsonContent.Create(body) };
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            return request;
        }, cancellationToken);

    private static OtherListing ToListing(AniListMedia media)
    {
        string?[] names = [media.Title?.English, media.Title?.Romaji, media.Title?.Native, .. media.Synonyms ?? []];
        var titles = names.OfType<string>().Select(n => n.Trim()).Where(n => n.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return new OtherListing(media.Id, titles, media.StartDate?.Year, ImdbId: null, TvdbId: null)
        {
            StartDate = media.StartDate?.Date,
            EpisodeCount = media.Episodes,
        };
    }
}
