using System.Text.Json.Serialization;

namespace MediaRenamer.Providers.TvMaze;

/// <summary>A show as TVmaze lists it; <see cref="Embedded"/> holds its episodes when asked for with <c>?embed=episodes</c>.</summary>
internal sealed record TvMazeShow(
    int Id,
    string? Name,
    string? Premiered,
    TvMazeExternals? Externals,
    string? Status = null,
    IReadOnlyList<string>? Genres = null,
    TvMazeImage? Image = null,
    [property: JsonPropertyName("_embedded")] TvMazeEmbedded? Embedded = null);
