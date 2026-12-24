using System.Globalization;
using MediaRenamer.Tracker.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MediaRenamer.Tracker.Library;

/// <summary>
/// How often the library is scanned and watched states are synced with Jellyfin. Starts from the configuration
/// (<c>Tracker__ScanIntervalHours</c>, <c>Tracker__JellyfinSyncMinutes</c>); a choice made on the settings page is saved in
/// the database and wins over it. <see cref="LibraryWorker"/> follows changes at once.
/// </summary>
public sealed class TrackerSchedule(IOptions<TrackerOptions> options)
{
    public const string ScanKey = "ScanEveryMinutes";
    public const string SyncKey = "JellyfinSyncEveryMinutes";

    private readonly Lock _lock = new();
    private TimeSpan? _scanEvery = Every(options.Value.ScanIntervalHours * 60);
    private TimeSpan? _syncEvery = Every(options.Value.JellyfinSyncMinutes);
    private DateTimeOffset? _nextScan;

    /// <summary>Raised when an interval changes, so the worker can plan again.</summary>
    public event Action? Changed;

    /// <summary>Null: only when asked ("Scan now", or the desktop app after a move).</summary>
    public TimeSpan? ScanEvery
    {
        get
        {
            lock (_lock)
            {
                return _scanEvery;
            }
        }
    }

    /// <summary>Null: no sync between scans.</summary>
    public TimeSpan? SyncEvery
    {
        get
        {
            lock (_lock)
            {
                return _syncEvery;
            }
        }
    }

    /// <summary>When the worker plans the next scan; null when scans run only when asked.</summary>
    public DateTimeOffset? NextScan
    {
        get
        {
            lock (_lock)
            {
                return _nextScan;
            }
        }

        set
        {
            lock (_lock)
            {
                _nextScan = value;
            }
        }
    }

    /// <summary>Reads the intervals chosen on the settings page, if any. Call once at start.</summary>
    public async Task LoadAsync(TrackerDbContext db, CancellationToken cancellationToken = default)
    {
        var saved = await db.Settings.AsNoTracking().Where(s => s.Key == ScanKey || s.Key == SyncKey)
            .ToDictionaryAsync(s => s.Key, s => s.Value, cancellationToken);
        lock (_lock)
        {
            if (Minutes(saved.GetValueOrDefault(ScanKey)) is { } scan)
            {
                _scanEvery = Every(scan);
            }

            if (Minutes(saved.GetValueOrDefault(SyncKey)) is { } sync)
            {
                _syncEvery = Every(sync);
            }
        }
    }

    /// <summary>Saves new intervals (null: off) and tells the worker.</summary>
    public async Task SetAsync(TrackerDbContext db, TimeSpan? scanEvery, TimeSpan? syncEvery, CancellationToken cancellationToken = default)
    {
        await SaveAsync(db, ScanKey, scanEvery, cancellationToken);
        await SaveAsync(db, SyncKey, syncEvery, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        lock (_lock)
        {
            _scanEvery = scanEvery;
            _syncEvery = syncEvery;
        }

        Changed?.Invoke();
    }

    private static async Task SaveAsync(TrackerDbContext db, string key, TimeSpan? every, CancellationToken cancellationToken)
    {
        var value = ((int)(every?.TotalMinutes ?? 0)).ToString(CultureInfo.InvariantCulture);
        if (await db.Settings.FindAsync([key], cancellationToken) is { } setting)
        {
            setting.Value = value;
        }
        else
        {
            db.Settings.Add(new TrackerSetting { Key = key, Value = value });
        }
    }

    private static double? Minutes(string? text) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var minutes) ? minutes : null;

    private static TimeSpan? Every(double minutes) => minutes > 0 ? TimeSpan.FromMinutes(minutes) : null;
}
