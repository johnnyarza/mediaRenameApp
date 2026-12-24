using System.Text.RegularExpressions;
using MediaRenamer.Core.Tracking;

namespace MediaRenamer.Tracker.Notifications;

/// <summary>What a notification says: the show as the title, the episodes that aired in the body.</summary>
public static partial class NotificationText
{
    private const int MostListed = 4;

    /// <param name="episodes">Episodes of one show that aired on the same day.</param>
    /// <param name="airedToday">False: they aired yesterday (the check runs late, or the tracker was off).</param>
    /// <param name="addedByHand">A show added by hand has no files, so "not in your library" would say nothing.</param>
    public static (string Title, string Body) For(string show, IReadOnlyList<EpisodeItem> episodes, bool airedToday, bool addedByHand)
    {
        var when = airedToday ? "aired today" : "aired yesterday";
        var ordered = episodes.OrderBy(e => e.Season).ThenBy(e => e.Number).ToList();
        string what;
        if (ordered.Count == 1)
        {
            var episode = ordered[0];
            what = HasRealTitle(episode) ? $"{Label(episode)} · {episode.Title} {when}." : $"{Label(episode)} {when}.";
        }
        else
        {
            var labels = string.Join(", ", ordered.Take(MostListed).Select(Label)) + (ordered.Count > MostListed ? ", …" : "");
            what = $"{ordered.Count} episodes {when}: {labels}.";
        }

        return (show, addedByHand ? what : $"{what} Not in your library yet.");
    }

    public static string Label(EpisodeItem episode) => $"S{episode.Season:00}E{episode.Number:00}";

    // TMDB fills unknown titles with "Episode 5": nothing worth repeating.
    private static bool HasRealTitle(EpisodeItem episode) =>
        !string.IsNullOrWhiteSpace(episode.Title) && !PlaceholderTitle().IsMatch(episode.Title);

    [GeneratedRegex(@"^(Episode|Episodio|Épisode|Folge|第)\s*\d+\s*話?$", RegexOptions.IgnoreCase)]
    private static partial Regex PlaceholderTitle();
}
