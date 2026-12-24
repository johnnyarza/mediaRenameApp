namespace MediaRenamer.Providers.Tmdb.Dto;

/// <summary>A genre in TMDB's details: 16 is Animation.</summary>
internal sealed record TmdbGenre(int Id, string? Name);
