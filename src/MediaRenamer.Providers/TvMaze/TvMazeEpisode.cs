namespace MediaRenamer.Providers.TvMaze;

/// <summary>An episode; specials have no <see cref="Number"/>.</summary>
internal sealed record TvMazeEpisode(string? Name, int Season, int? Number, string? Airdate);
