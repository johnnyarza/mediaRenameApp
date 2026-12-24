namespace MediaRenamer.Core.Planning;

/// <summary>How a show's absolute episode numbers ("- 105") end up in the new names.</summary>
public enum ShowNumbering
{
    /// <summary>Not chosen yet (Settings say "ask for each show"): names use seasons, and rows show "Check" until the user picks.</summary>
    NotChosen,

    /// <summary>"105" becomes the matching season and episode, such as S05E12.</summary>
    ConvertToSeason,

    /// <summary>"105" stays: the name gets S01E105 (or {Absolute} where the template uses it).</summary>
    KeepAbsolute,
}
