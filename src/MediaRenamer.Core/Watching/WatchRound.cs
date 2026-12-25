namespace MediaRenamer.Core.Watching;

/// <summary>What one look at the watched folders found.</summary>
/// <param name="Finished">New files that are done downloading, to hand over (and then record in the ledger).</param>
/// <param name="Settling">Whether some new files are still changing, or not yet seen long enough: look again soon.</param>
public sealed record WatchRound(IReadOnlyList<WatchedFile> Finished, bool Settling)
{
    /// <summary>Files the torrent client still marks unfinished (".!qB"): downloads still running.</summary>
    public int Downloading { get; init; }

    /// <summary>A watched folder couldn't be read (the server is off, the folder is gone).</summary>
    public bool Unreadable { get; init; }

    public static WatchRound Nothing { get; } = new([], false);
}
