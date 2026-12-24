namespace MediaRenamer.Tracker.Library;

/// <summary>What a watched tick did.</summary>
/// <param name="Changed">Episodes or movies whose state changed.</param>
/// <param name="Waiting">How many of them Jellyfin didn't get yet: they are written at the next sync.</param>
public sealed record WatchedResult(int Changed, int Waiting);
