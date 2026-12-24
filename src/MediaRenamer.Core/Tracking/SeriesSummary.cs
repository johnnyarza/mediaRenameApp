namespace MediaRenamer.Core.Tracking;

/// <summary>A show in the library with its episode counts (GET /api/series).</summary>
/// <param name="Library">"Tv" or "Anime".</param>
/// <param name="FolderName">The show's folder in the library; null for a show added by hand.</param>
/// <param name="Problem">Why it isn't matched to TMDB, or null.</param>
/// <param name="Watched">Watched episodes that are in the library (aired ones, for a show added by hand).</param>
/// <param name="Aired">For a show added by hand: its aired episodes (none are in the library, none count as missing).</param>
/// <param name="AddedByHand">Added on the Library page, not found in a library folder.</param>
public sealed record SeriesSummary(
    int Id,
    string Title,
    int? Year,
    int? TmdbId,
    string Library,
    string? FolderName,
    string? Status,
    DateOnly? NextAirDate,
    int InLibrary,
    int Missing,
    int Upcoming,
    string? Problem,
    int Watched = 0,
    string? PosterUrl = null,
    int Aired = 0,
    bool AddedByHand = false);
