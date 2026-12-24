namespace MediaRenamer.Tracker.Data;

/// <summary>A video file in a library folder.</summary>
public sealed class MediaFile
{
    public int Id { get; set; }

    public int LibraryRootId { get; set; }

    public LibraryRoot LibraryRoot { get; set; } = null!;

    /// <summary>Path under the library root, with / separators: "Breaking Bad (2008)/Season 01/Breaking Bad - S01E01.mkv".</summary>
    public required string RelativePath { get; set; }

    public long Size { get; set; }

    /// <summary>Last write time (UTC). With <see cref="Size"/>, tells whether the file changed since the last scan.</summary>
    public DateTime ModifiedAt { get; set; }

    public int? SeriesId { get; set; }

    public Series? Series { get; set; }

    public int? MovieId { get; set; }

    public Movie? Movie { get; set; }

    /// <summary>Season read from the name; null for absolute numbering.</summary>
    public int? ParsedSeason { get; set; }

    /// <summary>Episode numbers read from the name, comma-separated: "1" or "1,2". Absolute numbers when <see cref="ParsedSeason"/> is null.</summary>
    public string? ParsedEpisodes { get; set; }

    /// <summary>Why the file can't be linked ("Needs attention"); null when it is fine.</summary>
    public string? Problem { get; set; }

    public List<EpisodeFile> Episodes { get; set; } = [];
}
