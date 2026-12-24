namespace MediaRenamer.App.Features.Rename;

/// <summary>What the watch list did with the files the watch folder handed over, for the tray notification.</summary>
/// <param name="Added">Files new to the list.</param>
/// <param name="Renamed">Of those, the ones renamed without asking (Settings → Watch folder → Rename and move automatically).</param>
/// <param name="Moved">The renamed files were also moved into the library.</param>
/// <param name="Waiting">Files still on the Watch folder page for you to check.</param>
public sealed record WatchRun(int Added, int Renamed, bool Moved, int Waiting)
{
    /// <summary>What the files are, for the notification: videos, tracks, or files when both came.</summary>
    public FoundKind Kind { get; init; }

    /// <summary>The batch "Undo" on the notification puts back: the move when there was one, else the rename.</summary>
    public string? UndoBatchId { get; init; }

    /// <summary>"Rename and move automatically" was on, but none of the files came out Ready.</summary>
    public bool AutoRenameOn { get; init; }

    public static WatchRun Found(int added) => new(added, 0, false, added);

    /// <summary>"1 video", "12 new tracks", "3 files".</summary>
    public string Count(int n, string? adjective = null)
    {
        var noun = Kind switch
        {
            FoundKind.Music => n == 1 ? "track" : "tracks",
            FoundKind.Mixed => n == 1 ? "file" : "files",
            _ => n == 1 ? "video" : "videos",
        };
        return adjective is null ? $"{n} {noun}" : $"{n} {adjective} {noun}";
    }
}
