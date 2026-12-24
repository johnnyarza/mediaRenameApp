namespace MediaRenamer.App.Features.Rename.EditEpisode;

/// <summary>The "This file is" choice in Edit episode.</summary>
public enum EditEpisodeMode
{
    Episode,

    /// <summary>A special: season 0 on TMDB.</summary>
    Special,

    /// <summary>Not an episode (an extra, a sample): left out of the rename.</summary>
    Skip,
}
