namespace MediaRenamer.Providers.Tmdb.Dto;

/// <summary>A show in /search/tv results.</summary>
internal sealed record TmdbShowResult(
    int Id,
    string? Name,
    string? OriginalName,
    string? FirstAirDate,
    string? Overview,
    string? PosterPath);
