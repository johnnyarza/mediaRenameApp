using System.Text.Json.Serialization;

namespace MediaRenamer.Core.Library;

/// <summary>A folder "Delete the source folder" didn't delete, and why. Kept in the batch's journal for History.</summary>
/// <param name="Folder">The full path.</param>
/// <param name="FileCount">For <see cref="LeftFolderReason.StillHasFiles"/>: how many files keep it.</param>
/// <param name="Examples">For <see cref="LeftFolderReason.StillHasFiles"/>: a few of those files, by their path in the folder.</param>
/// <param name="CameBack">It was deleted after the move, then appeared again (Jellyfin's rescan) and this time stayed.</param>
public sealed record LeftFolder(
    string Folder, LeftFolderReason Reason, int FileCount = 0, IReadOnlyList<string>? Examples = null, bool CameBack = false)
{
    /// <summary>
    /// The folder should have gone but couldn't, or came back after it was deleted: worth a warning. Kept on purpose
    /// straight after the move is not.
    /// </summary>
    [JsonIgnore]
    public bool IsProblem => Reason != LeftFolderReason.StillHasFiles || CameBack;
}
