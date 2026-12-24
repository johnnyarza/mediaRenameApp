namespace MediaRenamer.Core.Tracking;

/// <summary>A movie in the library (GET /api/movies).</summary>
/// <param name="FolderName">The movie's folder in the library; null for a movie added by hand.</param>
/// <param name="AddedByHand">Added on the Library page, not found in a library folder.</param>
public sealed record MovieItem(
    int Id,
    string Title,
    int? Year,
    int? TmdbId,
    string? FolderName,
    int Files,
    string? Problem,
    bool Watched,
    string? PosterUrl = null,
    bool InJellyfin = false,
    bool AddedByHand = false);
