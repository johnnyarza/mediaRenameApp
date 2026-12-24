namespace MediaRenamer.Providers.TvMaze;

/// <summary>One result of TVmaze's /search/shows.</summary>
internal sealed record TvMazeSearchResult(TvMazeShow? Show);
