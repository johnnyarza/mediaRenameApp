namespace MediaRenamer.Providers.Tmdb.Dto;

/// <summary>An episode inside /tv/{id}/season/{number}.</summary>
internal sealed record TmdbEpisode(int SeasonNumber, int EpisodeNumber, string? Name, string? AirDate);
