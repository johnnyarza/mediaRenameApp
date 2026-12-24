namespace MediaRenamer.Core.Tracking;

/// <summary>Where an episode stands in the library (PLAN 10.3).</summary>
public enum EpisodeState
{
    /// <summary>A file is linked to the episode.</summary>
    InLibrary,

    /// <summary>Aired, monitored, no file.</summary>
    Missing,

    /// <summary>Airs in the future, or the date isn't known yet.</summary>
    Upcoming,

    /// <summary>Turned off (specials by default), so it doesn't count as missing.</summary>
    NotMonitored,

    /// <summary>Aired, in a show added by hand: no file is expected, so it never counts as missing.</summary>
    Aired,
}
