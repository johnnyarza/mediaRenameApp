namespace MediaRenamer.Core.Naming;

/// <summary>What fills a template's tokens. Missing values render as nothing, and empty "()" around them are removed.</summary>
public sealed record TemplateValues
{
    /// <summary>Show name, for episodes and show folders.</summary>
    public string? Show { get; init; }

    /// <summary>Episode title, or the movie title for movies.</summary>
    public string? Title { get; init; }

    public int? Year { get; init; }

    public int? Season { get; init; }

    /// <summary>Episode numbers; two or more for a multi-episode file.</summary>
    public IReadOnlyList<int> Episodes { get; init; } = [];

    /// <summary>Episode number counted from the show's first episode (anime).</summary>
    public int? Absolute { get; init; }

    public string? Resolution { get; init; }

    /// <summary>A music track's artist.</summary>
    public string? Artist { get; init; }

    /// <summary>A music album's artist ("Various Artists" for a compilation).</summary>
    public string? AlbumArtist { get; init; }

    public string? Album { get; init; }

    /// <summary>The disc number; left empty for an album of one disc, so "{Disc}-{Track:00}" gives "05".</summary>
    public int? Disc { get; init; }

    public int? Track { get; init; }
}
