namespace MediaRenamer.Core.Metadata;

/// <summary>A movie as it appears in search results.</summary>
/// <param name="Id">The provider's id (TMDB id), also used in "[tmdbid-…]" folder tags.</param>
/// <param name="Year">Release year, if known.</param>
public sealed record MovieSummary(
    int Id,
    string Title,
    int? Year,
    string? OriginalTitle,
    string? Overview,
    Uri? PosterUrl);
