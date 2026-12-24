using MediaRenamer.Core.Tracking;

namespace MediaRenamer.Tracker.Library;

public static class EpisodeStateRules
{
    /// <param name="monitored">False when the episode or its season is turned off.</param>
    /// <param name="today">Today where the server is (air dates are dates only).</param>
    /// <param name="addedByHand">The show was added by hand: aired episodes have no file and aren't missing.</param>
    public static EpisodeState Of(bool hasFile, bool monitored, DateOnly? airDate, DateOnly today, bool addedByHand = false) =>
        hasFile ? EpisodeState.InLibrary
        : !monitored ? EpisodeState.NotMonitored
        : airDate is null || airDate > today ? EpisodeState.Upcoming
        : addedByHand ? EpisodeState.Aired
        : EpisodeState.Missing;
}
