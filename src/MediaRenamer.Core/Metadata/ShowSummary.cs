namespace MediaRenamer.Core.Metadata;

/// <summary>A show as it appears in search results.</summary>
/// <param name="Id">The provider's id (TMDB id), also used in "[tmdbid-…]" folder tags.</param>
/// <param name="Year">Year of the first episode, if known.</param>
/// <param name="OriginalName">Name in the original language (for anime, often the Japanese title).</param>
public sealed record ShowSummary(
    int Id,
    string Name,
    int? Year,
    string? OriginalName,
    string? Overview,
    Uri? PosterUrl);
