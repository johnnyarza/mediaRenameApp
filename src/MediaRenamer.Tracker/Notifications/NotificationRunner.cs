using MediaRenamer.Tracker.Data;
using Microsoft.EntityFrameworkCore;

namespace MediaRenamer.Tracker.Notifications;

/// <summary>
/// One round of notifications: makes the new ones, then sends to the phone what hasn't reached it yet (from the last day,
/// so ntfy being down for a while doesn't lose them, and turning ntfy on later doesn't send old ones).
/// </summary>
public sealed class NotificationRunner(
    TrackerDbContext db,
    NotificationPlanner planner,
    NtfySettingsStore settingsStore,
    NtfyClient ntfy,
    TimeProvider time,
    ILogger<NotificationRunner> logger)
{
    private static readonly TimeSpan Retry = TimeSpan.FromDays(1);

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        await planner.PlanAsync(cancellationToken);

        var settings = await settingsStore.LoadAsync(cancellationToken);
        if (!settings.CanSend)
        {
            return;
        }

        var since = time.GetUtcNow().UtcDateTime - Retry;
        var unsent = await db.Notifications.Where(n => !n.SentToPhone && n.CreatedAt >= since).OrderBy(n => n.Id).ToListAsync(cancellationToken);
        foreach (var notification in unsent)
        {
            try
            {
                await ntfy.SendAsync(settings, notification.Title, notification.Body, Link(settings, notification), cancellationToken);
                notification.SentToPhone = true;
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (NtfyException ex)
            {
                logger.LogWarning("Notification not sent to ntfy, trying again later: {Reason}", ex.Message);
                return;
            }
        }
    }

    /// <summary>The show's page on the tracker, when the page address is known.</summary>
    public static Uri? Link(NtfySettings settings, Notification notification) =>
        notification.SeriesId is { } id && Uri.TryCreate(settings.PageAddress, UriKind.Absolute, out var page)
            ? new Uri(page, $"series/{id}")
            : null;
}
