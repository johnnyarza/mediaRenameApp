namespace MediaRenamer.Tracker.Web;

public enum LibrarySort
{
    Title,

    /// <summary>Soonest next episode first; shows without one after, by title.</summary>
    NextEpisode,

    /// <summary>Most missing episodes first.</summary>
    Missing,
}
