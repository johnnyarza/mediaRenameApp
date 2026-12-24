namespace MediaRenamer.Core.Settings;

/// <summary>How a file holding two or more episodes is numbered.</summary>
public enum MultiEpisodeStyle
{
    /// <summary>S01E01-E02 (Jellyfin and Plex read this as a range).</summary>
    Range,

    /// <summary>S01E01E02.</summary>
    Chain,
}
