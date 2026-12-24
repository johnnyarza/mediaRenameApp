using MediaRenamer.Tracker.Library;

namespace MediaRenamer.Tracker.Web;

/// <summary>What the toasts say after a change.</summary>
public static class ToastText
{
    /// <param name="what">"S01E02", "Season 1", a show or movie title.</param>
    public static (string Text, BadgeTone Tone) Watched(WatchedResult result, bool watched, string what)
    {
        var state = watched ? "watched" : "unwatched";
        if (result.Changed == 0)
        {
            return watched
                ? ($"{what}: nothing to mark. Episodes that haven't aired can't be marked watched.", BadgeTone.Neutral)
                : ($"{what}: nothing to change.", BadgeTone.Neutral);
        }

        var subject = result.Changed == 1 ? what : $"{what}: {result.Changed} episodes";
        return result.Waiting == 0
            ? ($"{subject} marked {state} in Jellyfin.", BadgeTone.Success)
            : ($"{subject} marked {state} here. Jellyfin gets it at the next sync (not found in Jellyfin, or it couldn't be reached).", BadgeTone.Warning);
    }

    public static (string Text, BadgeTone Tone) Monitored(string season, bool monitored) => monitored
        ? ($"{season} is monitored: its missing episodes count.", BadgeTone.Success)
        : ($"{season} isn't monitored: its episodes don't count as missing.", BadgeTone.Neutral);

    /// <summary>"Unmonitor" on the Missing page: one episode ("S05E01") or all of a show's ("Breaking Bad", several).</summary>
    public static (string Text, BadgeTone Tone) EpisodesMonitored(string what, int count, bool monitored) => (count, monitored) switch
    {
        (1, true) => ($"{what} is monitored again: it counts as missing.", BadgeTone.Success),
        (1, false) => ($"{what} isn't monitored: it doesn't count as missing.", BadgeTone.Neutral),
        (_, true) => ($"{count} episodes of {what} are monitored again.", BadgeTone.Success),
        _ => ($"{count} episodes of {what} aren't monitored any more: they don't count as missing.", BadgeTone.Neutral),
    };

    public static (string Text, BadgeTone Tone) Failed(string what, Exception ex) => ($"{what} failed: {ex.Message}", BadgeTone.Danger);
}
