namespace MediaRenamer.Core.Metadata;

/// <summary>
/// A source of show, episode and movie information (TMDB). TVmaze and AniList are <see cref="IOtherSource"/>s.
/// Every call can throw <see cref="MetadataException"/>.
/// </summary>
public interface IMetadataProvider
{
    /// <summary>Name shown to the user, such as "TMDB".</summary>
    string Name { get; }

    /// <summary>Shows whose name matches <paramref name="query"/>, best match first.</summary>
    /// <param name="year">Year the show started, to narrow the search; null to search all years.</param>
    Task<IReadOnlyList<ShowSummary>> SearchShowsAsync(string query, int? year, CancellationToken cancellationToken = default);

    /// <summary>A show with its list of seasons (without episodes).</summary>
    Task<ShowDetails> GetShowAsync(int showId, CancellationToken cancellationToken = default);

    /// <summary>One season with all its episodes. Season 0 holds the specials.</summary>
    Task<SeasonDetails> GetSeasonAsync(int showId, int seasonNumber, CancellationToken cancellationToken = default);

    /// <summary>Movies whose title matches <paramref name="query"/>, best match first.</summary>
    /// <param name="year">Release year, to narrow the search; null to search all years.</param>
    Task<IReadOnlyList<MovieSummary>> SearchMoviesAsync(string query, int? year, CancellationToken cancellationToken = default);

    Task<MovieSummary> GetMovieAsync(int movieId, CancellationToken cancellationToken = default);

    /// <summary>The show with this TheTVDB or IMDb id (TheTVDB is tried first), or null when there is none.</summary>
    /// <remarks>Providers that can't look up ids keep this default.</remarks>
    Task<ShowSummary?> FindShowByIdAsync(string? imdbId, int? tvdbId, CancellationToken cancellationToken = default) =>
        Task.FromResult<ShowSummary?>(null);

    /// <summary>The other episode orders the source keeps for a show (TMDB's episode groups); empty when it keeps none.</summary>
    /// <remarks>Providers without other orders keep this default.</remarks>
    Task<IReadOnlyList<EpisodeGroupSummary>> GetEpisodeGroupsAsync(int showId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<EpisodeGroupSummary>>([]);

    /// <summary>One episode group with its seasons and episodes.</summary>
    Task<EpisodeGroup> GetEpisodeGroupAsync(string groupId, CancellationToken cancellationToken = default) =>
        throw new MetadataException(MetadataErrorKind.NotFound, "This source keeps no other episode orders.");
}
