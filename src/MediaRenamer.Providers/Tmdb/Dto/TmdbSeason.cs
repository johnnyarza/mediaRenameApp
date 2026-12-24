namespace MediaRenamer.Providers.Tmdb.Dto;

/// <summary>/tv/{id}/season/{number}: a season with its episodes.</summary>
internal sealed record TmdbSeason(int SeasonNumber, string? Name, IReadOnlyList<TmdbEpisode>? Episodes);
