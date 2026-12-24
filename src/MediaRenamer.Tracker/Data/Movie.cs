namespace MediaRenamer.Tracker.Data;

/// <summary>A movie folder in the movie library.</summary>
public sealed class Movie : IWatchable
{
    public int Id { get; set; }

    /// <summary>Null for one added by hand on the Library page (no folder, no files yet).</summary>
    public int? LibraryRootId { get; set; }

    public LibraryRoot? LibraryRoot { get; set; }

    /// <summary>The folder's name right under the library root: "Inception (2010) [tmdbid-27205]".</summary>
    public string? FolderName { get; set; }

    /// <summary>Added by hand ("Add" on the Library page): kept until removed; joined to its folder when the files arrive.</summary>
    public bool AddedByHand { get; set; }

    public required string Title { get; set; }

    public int? Year { get; set; }

    public int? TmdbId { get; set; }

    public string? MatchProblem { get; set; }

    /// <summary>TMDB poster (185 px wide), shown in the web pages.</summary>
    public string? PosterUrl { get; set; }

    /// <summary>When title, year and poster were fetched from TMDB (UTC): once, after the match.</summary>
    public DateTime? RefreshedAt { get; set; }

    public List<MediaFile> Files { get; set; } = [];

    public bool Watched { get; set; }

    public DateTime? WatchedAt { get; set; }

    public long PositionTicks { get; set; }

    public string? JellyfinId { get; set; }

    public bool WatchPending { get; set; }
}
