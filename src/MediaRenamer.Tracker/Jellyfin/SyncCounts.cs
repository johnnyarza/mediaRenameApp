namespace MediaRenamer.Tracker.Jellyfin;

/// <param name="Read">Episodes and movies whose state was read from Jellyfin.</param>
/// <param name="Written">Changes made in the app and written to Jellyfin.</param>
/// <param name="Restored">Items Jellyfin re-created (after a rename) that got their watched state and position back.</param>
public sealed record SyncCounts(int Read, int Written, int Restored);
