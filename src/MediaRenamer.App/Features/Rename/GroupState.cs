namespace MediaRenamer.App.Features.Rename;

/// <summary>Where a group is in matching.</summary>
public enum GroupState
{
    /// <summary>Searching TMDB or loading episodes.</summary>
    Matching,

    Matched,

    /// <summary>Nothing found automatically: the user uses "Find the show".</summary>
    NotMatched,

    /// <summary>TMDB couldn't be reached (or the key is missing): the user can retry.</summary>
    Failed,
}
