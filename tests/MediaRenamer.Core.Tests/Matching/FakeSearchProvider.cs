using MediaRenamer.Core.Metadata;

namespace MediaRenamer.Core.Tests.Matching;

/// <summary>TMDB stand-in for searches: results by query, shows by outside id, and the queries it was asked.</summary>
internal sealed class FakeSearchProvider : IMetadataProvider
{
    public Dictionary<string, List<ShowSummary>> Shows { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, List<MovieSummary>> Movies { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Shows by "tvdb:452595" or "imdb:tt…".</summary>
    public Dictionary<string, ShowSummary> ById { get; } = [];

    public List<string> Asked { get; } = [];

    public Dictionary<int, ShowDetails> Details { get; } = [];

    public Dictionary<(int Show, int Season), SeasonDetails> Seasons { get; } = [];

    public string Name => "Fake";

    public static ShowSummary Show(int id, string name, int? year, string? original = null) => new(id, name, year, original, null, null);

    public static MovieSummary Movie(int id, string title, int? year, string? original = null) => new(id, title, year, original, null, null);

    public Task<IReadOnlyList<ShowSummary>> SearchShowsAsync(string query, int? year, CancellationToken cancellationToken = default)
    {
        Asked.Add($"show:{query}");
        return Task.FromResult<IReadOnlyList<ShowSummary>>(Shows.GetValueOrDefault(query) ?? []);
    }

    public Task<IReadOnlyList<MovieSummary>> SearchMoviesAsync(string query, int? year, CancellationToken cancellationToken = default)
    {
        Asked.Add($"movie:{query}");
        return Task.FromResult<IReadOnlyList<MovieSummary>>(Movies.GetValueOrDefault(query) ?? []);
    }

    public Task<ShowSummary?> FindShowByIdAsync(string? imdbId, int? tvdbId, CancellationToken cancellationToken = default)
    {
        Asked.Add($"find:{tvdbId}/{imdbId}");
        return Task.FromResult(ById.GetValueOrDefault($"tvdb:{tvdbId}") ?? ById.GetValueOrDefault($"imdb:{imdbId}"));
    }

    public Task<ShowDetails> GetShowAsync(int showId, CancellationToken cancellationToken = default) =>
        Details.TryGetValue(showId, out var show) ? Task.FromResult(show) : throw new NotSupportedException();

    public Task<SeasonDetails> GetSeasonAsync(int showId, int seasonNumber, CancellationToken cancellationToken = default) =>
        Seasons.TryGetValue((showId, seasonNumber), out var season) ? Task.FromResult(season) : throw new NotSupportedException();

    public Task<MovieSummary> GetMovieAsync(int movieId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
}
