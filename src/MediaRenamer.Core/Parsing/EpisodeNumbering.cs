namespace MediaRenamer.Core.Parsing;

/// <summary>How the episode numbers in <see cref="ParsedName.Episodes"/> should be read.</summary>
public enum EpisodeNumbering
{
    /// <summary>Not an episode.</summary>
    None,

    /// <summary>Numbers within <see cref="ParsedName.Season"/> (S02E05, 2x05, "Season 2" folder).</summary>
    Seasonal,

    /// <summary>
    /// Numbers counted from the first episode of the show, with no season (anime "- 105").
    /// Matching later converts them to season and episode using the show's episode list.
    /// </summary>
    Absolute,
}
