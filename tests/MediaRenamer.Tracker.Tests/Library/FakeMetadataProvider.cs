using MediaRenamer.Core.Metadata;

namespace MediaRenamer.Tracker.Tests.Library;

/// <summary>TMDB stand-in: shows with their seasons, and search results by query.</summary>
internal sealed class FakeMetadataProvider : IMetadataProvider
{
    private readonly Dictionary<int, (ShowDetails Show, List<SeasonDetails> Seasons)> _shows = [];

    public Dictionary<string, List<ShowSummary>> ShowSearches { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, List<MovieSummary>> MovieSearches { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>What GetMovieAsync returns, by TMDB id (else a movie found by a search).</summary>
    public Dictionary<int, MovieSummary> Movies { get; } = [];

    /// <summary>Poster of a show added with AddShow, by TMDB id.</summary>
    public Dictionary<int, Uri> Posters { get; } = [];

    /// <summary>What FindShowByIdAsync returns, by "tvdb:452595" or "imdb:tt…".</summary>
    public Dictionary<string, ShowSummary> ShowsById { get; } = [];

    public int ShowRequests { get; private set; }

    public string Name => "Fake";

    /// <param name="seasons">Per season: its number and the air date of each episode (null = unknown).</param>
    public void AddShow(int id, string name, int year, string status, DateOnly? next, params (int Number, DateOnly?[] AirDates)[] seasons)
    {
        var summaries = seasons.Select(s => new SeasonSummary(s.Number, s.Number == 0 ? "Specials" : $"Season {s.Number}", s.AirDates.Length, null)).ToList();
        var details = seasons.Select(s => new SeasonDetails(id, s.Number, s.Number == 0 ? "Specials" : $"Season {s.Number}",
            [.. s.AirDates.Select((d, i) => new EpisodeInfo(s.Number, i + 1, $"Episode {i + 1}", d))])).ToList();
        _shows[id] = (new ShowDetails(id, name, year, null, summaries) { Status = status, NextEpisodeAirDate = next }, details);
    }

    public Task<ShowSummary?> FindShowByIdAsync(string? imdbId, int? tvdbId, CancellationToken cancellationToken = default) =>
        Task.FromResult(ShowsById.GetValueOrDefault($"tvdb:{tvdbId}") ?? ShowsById.GetValueOrDefault($"imdb:{imdbId}"));

    public Task<IReadOnlyList<ShowSummary>> SearchShowsAsync(string query, int? year, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ShowSummary>>(ShowSearches.GetValueOrDefault(query) ?? []);

    public Task<ShowDetails> GetShowAsync(int showId, CancellationToken cancellationToken = default)
    {
        ShowRequests++;
        return Task.FromResult(_shows[showId].Show with { PosterUrl = Posters.GetValueOrDefault(showId) });
    }

    public Task<SeasonDetails> GetSeasonAsync(int showId, int seasonNumber, CancellationToken cancellationToken = default) =>
        Task.FromResult(_shows[showId].Seasons.Single(s => s.Number == seasonNumber));

    public Task<IReadOnlyList<MovieSummary>> SearchMoviesAsync(string query, int? year, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<MovieSummary>>(MovieSearches.GetValueOrDefault(query) ?? []);

    public Task<MovieSummary> GetMovieAsync(int movieId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Movies.GetValueOrDefault(movieId) ?? MovieSearches.Values.SelectMany(m => m).FirstOrDefault(m => m.Id == movieId)
            ?? new MovieSummary(movieId, $"Movie {movieId}", null, null, null, null));
}
