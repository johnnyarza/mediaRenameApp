namespace MediaRenamer.Providers.Tmdb.Dto;

/// <summary>A season inside /tv/{id}.</summary>
internal sealed record TmdbSeasonSummary(int SeasonNumber, string? Name, int EpisodeCount, string? AirDate);
