using System.Threading.Channels;

namespace MediaRenamer.Tracker.Library;

/// <summary>
/// Runs <see cref="LibraryUpdate"/> at start, every few hours, and when asked through the API ("Rescan", or "library
/// changed" from the desktop app). Between updates, syncs the watched state with Jellyfin every few minutes.
/// </summary>
public sealed class LibraryWorker(IServiceScopeFactory scopes, TrackerSchedule schedule, ILogger<LibraryWorker> logger) : BackgroundService
{
    private readonly Channel<bool> _requests = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });
    private CancellationTokenSource _replan = new();
    private int _refreshJellyfin;

    private enum Wake
    {
        Requested,
        TimeUp,
        Replan,
    }

    /// <summary>Asks for an update soon. Requests made while one is waiting are merged into it.</summary>
    /// <param name="refreshJellyfinFirst">Let Jellyfin scan its libraries before the update (after files were renamed or moved).</param>
    public void RequestScan(bool refreshJellyfinFirst = false)
    {
        if (refreshJellyfinFirst)
        {
            Interlocked.Exchange(ref _refreshJellyfin, 1);
        }

        _requests.Writer.TryWrite(true);
    }

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        schedule.Changed += Replan;
        return base.StartAsync(cancellationToken);
    }

    public override Task StopAsync(CancellationToken cancellationToken)
    {
        schedule.Changed -= Replan;
        return base.StopAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        DateTime? lastScan = null;
        while (!stoppingToken.IsCancellationRequested)
        {
            // Read every time: the settings page can change the intervals at any moment.
            var scanEvery = schedule.ScanEvery;
            var syncEvery = schedule.SyncEvery;
            DateTime? nextScan = scanEvery is { } every ? (lastScan ?? DateTime.MinValue) + every : null;
            schedule.NextScan = nextScan is { } next ? new DateTimeOffset(Max(next, DateTime.UtcNow), TimeSpan.Zero) : null;

            var untilScan = nextScan is { } n ? Max(n - DateTime.UtcNow, TimeSpan.Zero) : Timeout.InfiniteTimeSpan;
            var wait = syncEvery is not { } sync || (untilScan != Timeout.InfiniteTimeSpan && untilScan <= sync) ? untilScan : sync;
            var wake = await WaitAsync(wait, stoppingToken);
            if (wake == Wake.Replan)
            {
                continue;
            }

            try
            {
                using var scope = scopes.CreateScope();
                var update = scope.ServiceProvider.GetRequiredService<LibraryUpdate>();
                if (wake == Wake.Requested || DateTime.UtcNow >= nextScan)
                {
                    await update.RunAsync(Interlocked.Exchange(ref _refreshJellyfin, 0) == 1, stoppingToken);
                    lastScan = DateTime.UtcNow;
                }
                else
                {
                    await update.SyncWatchedAsync(stoppingToken);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Library worker run failed");
            }
        }
    }

    private void Replan()
    {
        using var old = Interlocked.Exchange(ref _replan, new CancellationTokenSource());
        old.Cancel();
    }

    private async Task<Wake> WaitAsync(TimeSpan wait, CancellationToken stoppingToken)
    {
        var replan = _replan.Token;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, replan);
        if (wait != Timeout.InfiniteTimeSpan)
        {
            timeout.CancelAfter(wait);
        }

        try
        {
            await _requests.Reader.ReadAsync(timeout.Token);
            return Wake.Requested;
        }
        catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested)
        {
            return replan.IsCancellationRequested ? Wake.Replan : Wake.TimeUp;
        }
    }

    private static TimeSpan Max(TimeSpan a, TimeSpan b) => a > b ? a : b;

    private static DateTime Max(DateTime a, DateTime b) => a > b ? a : b;

    public override void Dispose()
    {
        _replan.Dispose();
        base.Dispose();
    }
}
