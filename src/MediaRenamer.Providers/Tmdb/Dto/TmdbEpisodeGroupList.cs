namespace MediaRenamer.Providers.Tmdb.Dto;

/// <summary>/tv/{id}/episode_groups: the other episode orders TMDB keeps for a show.</summary>
internal sealed record TmdbEpisodeGroupList(IReadOnlyList<TmdbEpisodeGroupListItem>? Results);

/// <summary>One episode group in the list, without its episodes.</summary>
internal sealed record TmdbEpisodeGroupListItem(string? Id, string? Name, int Type, int GroupCount, int EpisodeCount);
