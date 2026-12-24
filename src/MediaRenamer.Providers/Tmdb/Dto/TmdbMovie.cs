namespace MediaRenamer.Providers.Tmdb.Dto;

/// <summary>A movie in /search/movie results, and the /movie/{id} answer (which has the same fields and more).</summary>
internal sealed record TmdbMovie(
    int Id,
    string? Title,
    string? OriginalTitle,
    string? ReleaseDate,
    string? Overview,
    string? PosterPath);
