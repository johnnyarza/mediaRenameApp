namespace MediaRenamer.Tracker.Jellyfin;

/// <summary>How the last watched-state sync went; shown by GET /api/jellyfin.</summary>
public sealed class JellyfinState
{
    private readonly Lock _lock = new();

    public DateTimeOffset? LastSync { get; private set; }

    public string? LastError { get; private set; }

    public void Synced(DateTimeOffset at, string? error)
    {
        lock (_lock)
        {
            LastSync = at;
            LastError = error;
        }
    }
}
