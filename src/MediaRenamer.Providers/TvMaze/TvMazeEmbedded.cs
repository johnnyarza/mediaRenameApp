namespace MediaRenamer.Providers.TvMaze;

/// <summary>The parts of a show asked for with <c>?embed=</c>.</summary>
internal sealed record TvMazeEmbedded(IReadOnlyList<TvMazeEpisode>? Episodes);
