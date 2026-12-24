using MediaRenamer.Core.Library;

namespace MediaRenamer.App.Features.Rename.Move;

/// <summary>What the user chose in the "Move into library?" dialog.</summary>
/// <param name="Move">False for "Keep them where they are" (or closing the dialog).</param>
/// <param name="Remember">"Remember my answer": the choice becomes the Settings default and the dialog isn't asked again.</param>
public sealed record MoveDialogResult(
    bool Move,
    IReadOnlyDictionary<LibraryKind, string> Roots,
    LibraryMoveOptions Options,
    bool DeleteEmptySourceFolders,
    bool Remember);
