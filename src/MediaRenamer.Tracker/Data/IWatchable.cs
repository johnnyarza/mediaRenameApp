namespace MediaRenamer.Tracker.Data;

/// <summary>An episode or movie with the signed-in Jellyfin user's state.</summary>
public interface IWatchable
{
    bool Watched { get; set; }

    /// <summary>When it was last played (UTC), from Jellyfin.</summary>
    DateTime? WatchedAt { get; set; }

    /// <summary>Resume position, in Jellyfin's ticks (100 ns).</summary>
    long PositionTicks { get; set; }

    /// <summary>The Jellyfin item last seen for it. A different id later means Jellyfin re-created the item (after a rename).</summary>
    string? JellyfinId { get; set; }

    /// <summary>Changed in the app but not written to Jellyfin yet (it was unreachable).</summary>
    bool WatchPending { get; set; }
}
