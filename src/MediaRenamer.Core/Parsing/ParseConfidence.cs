namespace MediaRenamer.Core.Parsing;

/// <summary>How sure the parser is about the season and episode it found.</summary>
public enum ParseConfidence
{
    /// <summary>Nothing found.</summary>
    None,

    /// <summary>
    /// A best guess the user should check, such as "Show 106" read as S01E06.
    /// The rename preview shows these rows with the "Check" status.
    /// </summary>
    Guess,

    /// <summary>An explicit marker such as S01E06, 1x06 or an anime "- 06" after a [Group] tag.</summary>
    High,
}
