namespace MediaRenamer.Providers.Tmdb.Dto;

/// <summary>/tv/{id}: a show with its season list.</summary>
internal sealed record TmdbShow(
    int Id,
    string? Name,
    string? OriginalName,
    string? FirstAirDate,
    string? PosterPath,
    IReadOnlyList<TmdbSeasonSummary>? Seasons,
    string? Status = null,
    TmdbEpisode? NextEpisodeToAir = null,
    IReadOnlyList<TmdbGenre>? Genres = null,
    string? OriginalLanguage = null,
    IReadOnlyList<string>? OriginCountry = null);
