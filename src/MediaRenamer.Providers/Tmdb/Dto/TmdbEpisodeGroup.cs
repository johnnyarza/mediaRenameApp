namespace MediaRenamer.Providers.Tmdb.Dto;

/// <summary>/tv/episode_group/{id}: an episode group with its parts ("groups") and their episodes.</summary>
internal sealed record TmdbEpisodeGroup(string? Id, string? Name, int Type, IReadOnlyList<TmdbEpisodeGroupPart>? Groups);

/// <summary>One part (a season of this order).</summary>
internal sealed record TmdbEpisodeGroupPart(string? Name, int Order, IReadOnlyList<TmdbEpisodeGroupEpisode>? Episodes);

/// <summary>An episode in a part: TMDB's own season and number, and its place in the part.</summary>
internal sealed record TmdbEpisodeGroupEpisode(int SeasonNumber, int EpisodeNumber, int Order);
