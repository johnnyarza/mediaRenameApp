namespace MediaRenamer.Core.Metadata;

/// <summary>A show or movie as another source (TVmaze, AniList) lists it, with what can find it on TMDB.</summary>
/// <param name="Id">The source's own id (for <see cref="IEpisodeSource.GetShowAsync"/>).</param>
/// <param name="Titles">Its names, the most useful first (for AniList: English, romaji, native, then other titles).</param>
/// <param name="Year">Year it started, if known.</param>
/// <param name="ImdbId">IMDb id such as "tt33043892", if the source knows it.</param>
/// <param name="TvdbId">TheTVDB id, if the source knows it.</param>
public sealed record OtherListing(int Id, IReadOnlyList<string> Titles, int? Year, string? ImdbId, int? TvdbId)
{
    /// <summary>The day its first episode aired, when the source knows it: places a part of a show in TMDB's season.</summary>
    public DateOnly? StartDate { get; init; }

    /// <summary>How many episodes it has, if known.</summary>
    public int? EpisodeCount { get; init; }
}
