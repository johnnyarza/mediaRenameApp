using MediaRenamer.App.Services.Notifications;
using MediaRenamer.Core.Settings;
using MediaRenamer.Core.Tracking;
using MediaRenamer.Providers.Tracker;

namespace MediaRenamer.App.Services.Tracker;

/// <summary>
/// While the app runs in the tray with notifications on, asks the tracker every few minutes for new notifications and
/// shows them as a Windows notification. The first look only remembers where the list stands, so old ones aren't shown.
/// </summary>
public sealed class TrackerNotificationPoller(SettingsService settings, TrackerConnectionStore store, TrackerClient client, DesktopNotifier notifier) : IDisposable
{
    private static readonly TimeSpan Every = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan FirstAfter = TimeSpan.FromSeconds(20);

    private readonly CancellationTokenSource _stop = new();

    /// <summary>Starts looking; a click on a notification opens its tracker page (<see cref="NotificationClick.TrackerPage"/>).</summary>
    public void Start()
    {
        var ui = SynchronizationContext.Current ?? throw new InvalidOperationException("Start the poller on the UI thread.");
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(FirstAfter, _stop.Token);
                using var timer = new PeriodicTimer(Every);
                do
                {
                    if (await CheckAsync(_stop.Token) is (var newest, var notice))
                    {
                        // Settings belong to the UI thread (Settings changes update the screens).
                        ui.Post(_ =>
                        {
                            settings.Update(s => s with { Desktop = s.Desktop with { LastNotificationId = newest } });
                            if (notice is not null)
                            {
                                notifier.Show(notice.Title, notice.Text, new NotificationClick(NotificationClick.TrackerPage, notice.Page));
                            }
                        }, null);
                    }
                }
                while (await timer.WaitForNextTickAsync(_stop.Token));
            }
            catch (OperationCanceledException)
            {
                // The app is closing.
            }
        });
    }

    /// <returns>The newest notification id and what to show (null on the first look), or null when there is nothing new.</returns>
    private async Task<(int Newest, DesktopNotice? Notice)?> CheckAsync(CancellationToken cancellationToken)
    {
        var desktop = settings.Current.Desktop;
        if (!desktop.RunInTray || !desktop.ShowNotifications
            || TrackerClient.ParseAddress(store.Address) is not { } address || store.AccessKey is not { } key)
        {
            return null;
        }

        try
        {
            var last = desktop.LastNotificationId;
            var fresh = await client.GetNotificationsAsync(address, key, last, cancellationToken);
            if (fresh.Count == 0)
            {
                return null;
            }

            var newest = fresh.Max(n => n.Id);
            return (newest, last == 0 ? null : DesktopNotice.For(fresh));
        }
        catch (TrackerException)
        {
            return null; // The tracker is off or unreachable: try again at the next round.
        }
    }

    public void Dispose()
    {
        _stop.Cancel();
        _stop.Dispose();
    }
}
