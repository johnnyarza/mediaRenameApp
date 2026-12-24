namespace MediaRenamer.Tracker.Jellyfin;

/// <summary>A series, episode or movie in Jellyfin with the signed-in user's state.</summary>
/// <param name="SeriesId">Jellyfin's id of the episode's series.</param>
/// <param name="EpisodeEnd">Last episode of a two-episode file (S01E01-E02), or null.</param>
/// <param name="Folder">The show or movie folder's name in Jellyfin's path: "Peacemaker (2022)". The same name as on the disk.</param>
public sealed record JellyfinItem(
    string Id,
    string? SeriesId,
    int? Season,
    int? Episode,
    int? EpisodeEnd,
    int? TmdbId,
    bool Played,
    long PositionTicks,
    DateTime? LastPlayed,
    string? Folder = null)
{
    /// <summary>Never played and never started: what a new item looks like after a rename.</summary>
    public bool IsFresh => !Played && PositionTicks == 0;
}
