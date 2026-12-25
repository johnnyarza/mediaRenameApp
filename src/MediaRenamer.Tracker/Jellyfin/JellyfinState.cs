namespace MediaRenamer.Tracker.Jellyfin;

/// <summary>How the last watched-state sync went, and Jellyfin's version; shown by GET /api/jellyfin.</summary>
public sealed class JellyfinState
{
    private readonly Lock _lock = new();

    public DateTimeOffset? LastSync { get; private set; }

    public string? LastError { get; private set; }

    /// <summary>Jellyfin's version as last read ("12.4.0"); null until read.</summary>
    public string? Version { get; private set; }

    public void SawVersion(string? version)
    {
        if (version is not null)
        {
            lock (_lock)
            {
                Version = version;
            }
        }
    }

    public void Synced(DateTimeOffset at, string? error)
    {
        lock (_lock)
        {
            LastSync = at;
            LastError = error;
        }
    }
}
