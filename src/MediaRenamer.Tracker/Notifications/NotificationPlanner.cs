using MediaRenamer.Core.Tracking;
using MediaRenamer.Tracker.Data;
using MediaRenamer.Tracker.Library;
using Microsoft.EntityFrameworkCore;

namespace MediaRenamer.Tracker.Notifications;

/// <summary>
/// Makes the notifications for episodes that have aired: monitored ones that aren't in the library, and the aired ones of
/// shows added by hand. One per show and day. Only today and yesterday count, so a first run, or a tracker that was off
/// for a while, doesn't send a flood of old episodes.
/// </summary>
public sealed class NotificationPlanner(TrackerDbContext db, LibraryQueries queries, TimeProvider time)
{
    /// <returns>The notifications made now.</returns>
    public async Task<IReadOnlyList<Notification>> PlanAsync(CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(time.GetLocalNow().DateTime);
        var aired = (await queries.NotNotifiedAsync(today.AddDays(-1), today, cancellationToken))
            .Where(e => e.State is EpisodeState.Missing or EpisodeState.Aired && !e.Watched)
            .ToList();
        if (aired.Count == 0)
        {
            return [];
        }

        var now = time.GetUtcNow().UtcDateTime;
        var made = new List<Notification>();
        foreach (var group in aired.GroupBy(e => (e.SeriesId, e.AirDate)).OrderBy(g => g.Key.AirDate).ThenBy(g => g.First().SeriesTitle))
        {
            var episodes = group.ToList();
            var (title, body) = NotificationText.For(episodes[0].SeriesTitle, episodes, group.Key.AirDate == today,
                episodes[0].State == EpisodeState.Aired);
            made.Add(new Notification { CreatedAt = now, SeriesId = group.Key.SeriesId, Title = title, Body = body });
        }

        // Both or neither: an episode marked as notified without its notification would never be mentioned.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var ids = aired.Select(e => e.Id).ToList();
        await db.Episodes.Where(e => ids.Contains(e.Id)).ExecuteUpdateAsync(set => set.SetProperty(e => e.NotifiedAt, now), cancellationToken);
        db.Notifications.AddRange(made);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return made;
    }
}
