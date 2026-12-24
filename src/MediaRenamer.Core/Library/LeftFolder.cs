using System.Text.Json.Serialization;

namespace MediaRenamer.Core.Library;

/// <summary>A folder "Delete the source folder" didn't delete, and why. Kept in the batch's journal for History.</summary>
/// <param name="Folder">The full path.</param>
/// <param name="FileCount">For <see cref="LeftFolderReason.StillHasFiles"/>: how many files keep it.</param>
/// <param name="Examples">For <see cref="LeftFolderReason.StillHasFiles"/>: a few of those files, by their path in the folder.</param>
public sealed record LeftFolder(string Folder, LeftFolderReason Reason, int FileCount = 0, IReadOnlyList<string>? Examples = null)
{
    /// <summary>The folder should have gone but couldn't: worth a warning. Kept on purpose is not.</summary>
    [JsonIgnore]
    public bool IsProblem => Reason != LeftFolderReason.StillHasFiles;
}
