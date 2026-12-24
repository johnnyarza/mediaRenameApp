using MediaRenamer.Core.Music;
using MediaRenamer.Core.Planning;

namespace MediaRenamer.Core.Renaming;

/// <summary>One video to rename or move, with its sidecar files. The sidecars are renamed only if the video is.</summary>
/// <param name="ReplaceExisting">
/// A file already at the new path is replaced; the old one is kept as a backup. When false, such a file is never touched
/// and the move fails.
/// </param>
/// <param name="IsLeftover">Undo of a set-aside leftover file (<see cref="JournalEntry.IsLeftover"/>): no video, not counted.</param>
/// <param name="Tags">Music tags to write to the file once it has its new name (<see cref="JournalEntry.Tags"/>).</param>
/// <param name="TagsBefore">The file's tags before, for Undo.</param>
public sealed record RenameJob(
    PlannedRename File,
    IReadOnlyList<PlannedRename> Sidecars,
    bool ReplaceExisting = false,
    bool IsLeftover = false,
    TagEdit? Tags = null,
    TagEdit? TagsBefore = null)
{
    public RenameJob(PlannedRename file)
        : this(file, [])
    {
    }
}
