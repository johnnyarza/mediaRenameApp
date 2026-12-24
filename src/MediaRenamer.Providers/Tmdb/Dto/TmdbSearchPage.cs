namespace MediaRenamer.Providers.Tmdb.Dto;

/// <summary>One page of TMDB search results (/search/tv, /search/movie).</summary>
internal sealed record TmdbSearchPage<T>(IReadOnlyList<T>? Results);
