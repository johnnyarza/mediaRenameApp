using MediaRenamer.Core.Library;

namespace MediaRenamer.Tracker.Data;

/// <summary>A show folder in the TV or anime library (or a show added by hand), and what TMDB says about the show.</summary>
public sealed class Series
{
    public int Id { get; set; }

    /// <summary>Null for one added by hand on the Library page (no folder, no files yet).</summary>
    public int? LibraryRootId { get; set; }

    public LibraryRoot? LibraryRoot { get; set; }

    /// <summary>The folder's name right under the library root: "Breaking Bad (2008) [tmdbid-1396]".</summary>
    public string? FolderName { get; set; }

    /// <summary>Added by hand ("Add" on the Library page): kept until removed; joined to its folder when the files arrive.</summary>
    public bool AddedByHand { get; set; }

    /// <summary>TV or anime: the library's kind for a scanned show, chosen when added by hand.</summary>
    public LibraryKind Kind { get; set; }

    /// <summary>The title: TMDB's once matched, read from the folder name before that.</summary>
    public required string Title { get; set; }

    public int? Year { get; set; }

    /// <summary>Null until matched.</summary>
    public int? TmdbId { get; set; }

    /// <summary>Why the folder couldn't be matched to TMDB; null when it is matched or not tried yet.</summary>
    public string? MatchProblem { get; set; }

    /// <summary>TMDB's status: "Returning Series", "Ended"…</summary>
    public string? Status { get; set; }

    public DateOnly? NextAirDate { get; set; }

    /// <summary>TMDB poster (185 px wide), shown in the web pages.</summary>
    public string? PosterUrl { get; set; }

    /// <summary>When seasons and episodes were last fetched from TMDB (UTC).</summary>
    public DateTime? RefreshedAt { get; set; }

    public List<Season> Seasons { get; set; } = [];

    public List<MediaFile> Files { get; set; } = [];
}
