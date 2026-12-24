namespace MediaRenamer.Providers.Tmdb.Dto;

/// <summary>The answer of /find/{id}: what TMDB has under an outside id.</summary>
internal sealed record TmdbFindResult(IReadOnlyList<TmdbShowResult>? TvResults);
