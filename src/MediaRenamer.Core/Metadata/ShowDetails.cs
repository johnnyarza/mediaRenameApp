namespace MediaRenamer.Core.Metadata;

/// <summary>A show and its seasons.</summary>
/// <param name="Seasons">Seasons in order; season 0 (specials) comes first when the show has one.</param>
public sealed record ShowDetails(
    int Id,
    string Name,
    int? Year,
    string? OriginalName,
    IReadOnlyList<SeasonSummary> Seasons,
    Uri? PosterUrl = null)
{
    /// <summary>Where the show comes from: "TMDB", or the <see cref="IEpisodeSource"/> for a show TMDB doesn't have.</summary>
    public string Source { get; init; } = "TMDB";

    /// <summary>
    /// For a show TMDB doesn't have: the TheTVDB or IMDb id its new folder is tagged with. <see cref="Id"/> is then the
    /// source's own id, not a TMDB id. Null for TMDB shows.
    /// </summary>
    public FolderId? OtherFolderId { get; init; }

    public bool IsOnTmdb => OtherFolderId is null;

    /// <summary>The id the show's new folder is tagged with.</summary>
    public FolderId FolderId => OtherFolderId ?? FolderId.Tmdb(Id);

    /// <summary>TMDB's status: "Returning Series", "Ended", "Canceled", "In Production"… Null when unknown.</summary>
    public string? Status { get; init; }

    /// <summary>Japanese animation (TMDB: Animation, from Japan): it goes into the anime library even with S01E01 names.</summary>
    public bool IsAnime { get; init; }

    /// <summary>
    /// Animation from Japan, China, Korea or Taiwan (TMDB has no anime genre: Animation, and that country or language).
    /// Settings → Anime decides whether the ones from outside Japan (donghua, aeni) go into the anime library too.
    /// </summary>
    public bool IsEastAsianAnimation { get; init; }

    /// <summary>When the next episode airs, if TMDB knows it.</summary>
    public DateOnly? NextEpisodeAirDate { get; init; }

    /// <summary>True when no new episodes are expected.</summary>
    public bool HasEnded => Status is "Ended" or "Canceled";

    /// <summary>Regular episodes in all seasons, specials not counted.</summary>
    public int EpisodeCount => Seasons.Where(s => s.Number > 0).Sum(s => s.EpisodeCount);

    /// <summary>Number of regular seasons, specials not counted.</summary>
    public int SeasonCount => Seasons.Count(s => s.Number > 0);
}
