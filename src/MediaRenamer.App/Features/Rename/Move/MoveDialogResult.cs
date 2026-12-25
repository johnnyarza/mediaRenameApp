using MediaRenamer.Core.Library;
using MediaRenamer.Core.Planning;

namespace MediaRenamer.App.Features.Rename.Move;

/// <summary>What the user chose in the "Move into library?" dialog.</summary>
/// <param name="Move">False for "Keep them where they are" (or closing the dialog).</param>
/// <param name="Remember">"Remember my answer": the choice becomes the Settings default and the dialog isn't asked again.</param>
/// <param name="DeleteLocked">The delete option was locked off (files from the watch folder, or right in a library folder): not a choice to remember.</param>
public sealed record MoveDialogResult(
    bool Move,
    IReadOnlyDictionary<LibraryKind, string> Roots,
    LibraryMoveOptions Options,
    bool DeleteEmptySourceFolders,
    bool Remember,
    bool DeleteLocked = false)
{
    /// <summary>"Add the id tag to the folder name": existing show or movie folders to rename before the move.</summary>
    public IReadOnlyList<PlannedRename> TagFolders { get; init; } = [];
}
