namespace MediaRenamer.Core.Parsing;

/// <summary>
/// What <see cref="FileNameParser"/> read from a file's name (and its folders).
/// Nothing here has been checked against TMDB yet: matching happens later.
/// </summary>
public sealed record ParsedName
{
    public MediaKind Kind { get; init; }

    /// <summary>Show or movie title, cleaned up ("Mr Robot", not "Mr.Robot"). Empty when nothing was found.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Year next to the title: the movie's year, or the show's when the name includes one ("Doctor Who (2005)").</summary>
    public int? Year { get; init; }

    /// <summary>Season number when <see cref="Numbering"/> is <see cref="EpisodeNumbering.Seasonal"/>; 0 means specials.</summary>
    public int? Season { get; init; }

    /// <summary>Episode numbers, in order. More than one for multi-episode files (S01E01-E02). Empty when not an episode.</summary>
    public IReadOnlyList<int> Episodes { get; init; } = [];

    public EpisodeNumbering Numbering { get; init; }

    /// <summary>Episode title written in the file name, if any ("Show - S01E01 - Pilot" gives "Pilot").</summary>
    public string? EpisodeTitle { get; init; }

    /// <summary>Release group: "[SubsPlease]" at the start or "-NTb" at the end of a release name.</summary>
    public string? ReleaseGroup { get; init; }

    /// <summary>Normalized resolution such as "1080p" or "2160p".</summary>
    public string? Resolution { get; init; }

    /// <summary>Release version: 1 normally, 2 or more for "v2", REPACK or PROPER. Used to prefer the newest copy.</summary>
    public int Version { get; init; } = 1;

    /// <summary>Movies: "Director's Cut", "Extended Edition"…; null for the regular version.</summary>
    public string? Edition { get; init; }

    /// <summary>Movies split over several files: 1 for "CD1" or "part1"; null for a single file.</summary>
    public int? Part { get; init; }

    public ParseConfidence Confidence { get; init; }

    /// <summary>File extension with the dot, lower case (".mkv").</summary>
    public string Extension { get; init; } = string.Empty;
}
