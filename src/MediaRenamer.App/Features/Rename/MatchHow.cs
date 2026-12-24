namespace MediaRenamer.App.Features.Rename;

/// <summary>How a group got its show or movie; shown in the side panel.</summary>
public enum MatchHow
{
    /// <summary>The name matched one TMDB result exactly.</summary>
    Automatic,

    /// <summary>The closest result, picked without an exact name match: the rows show "Check".</summary>
    Guess,

    /// <summary>The user picked this show for the same title before.</summary>
    Remembered,

    /// <summary>Picked in Find the show.</summary>
    Chosen,

    /// <summary>The plain TMDB search found nothing sure; another source (or another spelling) led to the TMDB entry.</summary>
    Found,
}
