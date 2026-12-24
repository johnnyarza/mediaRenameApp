namespace MediaRenamer.Tracker;

/// <summary>
/// The service's settings, from environment variables in Docker (<c>Tracker__AccessKey</c>, <c>Tracker__TvFolder</c>…)
/// or appsettings.json when run with <c>dotnet run</c>.
/// </summary>
public sealed class TrackerOptions
{
    public const string Section = "Tracker";

    /// <summary>The SQLite file. In Docker it lives on a volume: /data/tracker.db.</summary>
    public string DatabasePath { get; set; } = "tracker.db";

    /// <summary>Shared with the desktop app (Settings → Tracker server) until Jellyfin sign-in exists. Required.</summary>
    public string AccessKey { get; set; } = string.Empty;

    /// <summary>The server's own TMDB key: the desktop app's key is encrypted for one Windows user and can't be shared.</summary>
    public string? TmdbApiKey { get; set; }

    /// <summary>The library folders as the container sees them, for example /media/TvShows (mounted read-only).</summary>
    public string? TvFolder { get; set; }

    public string? AnimeFolder { get; set; }

    public string? MovieFolder { get; set; }

    /// <summary>Hours between library scans; the first runs at start. 0 scans only when asked (POST /api/scan).</summary>
    public double ScanIntervalHours { get; set; } = 6;

    /// <summary>Minutes between watched-state syncs with Jellyfin (between library scans). 0 turns them off.</summary>
    public double JellyfinSyncMinutes { get; set; } = 15;
}
