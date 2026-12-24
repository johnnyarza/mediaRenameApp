namespace MediaRenamer.Core.Tracking;

/// <summary>
/// What the desktop app shows for new tracker notifications. Windows shows one tray notification at a time, so several
/// become one: "3 episodes aired" with the shows in the text.
/// </summary>
/// <param name="Page">The tracker page a click opens: the show's, or Upcoming for several shows.</param>
public sealed record DesktopNotice(string Title, string Text, string Page)
{
    private const int MostNamed = 3;

    public static DesktopNotice? For(IReadOnlyList<NotificationItem> notifications)
    {
        if (notifications.Count == 0)
        {
            return null;
        }

        var ordered = notifications.OrderBy(n => n.Id).ToList();
        if (ordered.Count == 1)
        {
            var only = ordered[0];
            return new DesktopNotice(only.Title, only.Body, only.SeriesId is { } id ? $"series/{id}" : "upcoming");
        }

        var shows = ordered.Select(n => n.Title).Distinct().ToList();
        var named = string.Join(", ", shows.Take(MostNamed)) + (shows.Count > MostNamed ? $" and {shows.Count - MostNamed} more" : "");
        var page = ordered.Select(n => n.SeriesId).Distinct().ToList() is [{ } single] ? $"series/{single}" : "upcoming";
        return new DesktopNotice($"{ordered.Count} new notifications from your tracker", $"New episodes aired: {named}.", page);
    }
}
