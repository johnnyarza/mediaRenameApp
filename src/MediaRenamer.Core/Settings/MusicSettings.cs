namespace MediaRenamer.Core.Settings;

public sealed record MusicSettings
{
    /// <summary>
    /// Albums matched on MusicBrainz get its titles, artists, numbers and year in their tags too, not only in their
    /// names: Jellyfin's music library goes by the tags. Albums named from their own tags are never written to.
    /// </summary>
    public bool WriteTags { get; init; } = true;
}
