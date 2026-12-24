namespace MediaRenamer.Core.Watching;

/// <summary>A video or music file in a watched folder, as last seen.</summary>
public sealed record WatchedFile(string Path, long Size, DateTime LastWriteUtc)
{
    /// <summary>A music file: it is handed over only with the rest of its album's folder.</summary>
    public bool IsMusic { get; init; }

    /// <summary>
    /// A music file still downloading (<c>track.flac.!qB</c>): never handed over or remembered, it only holds back the
    /// finished tracks of its album.
    /// </summary>
    public bool IsUnfinished { get; init; }

    /// <summary>
    /// What a file is remembered by: its size and last write time, which a rename or a move doesn't change. So a file
    /// renamed in place, or put back by Undo, isn't brought up again under its new name.
    /// </summary>
    public string Key => $"{Size}:{LastWriteUtc.Ticks}";
}
