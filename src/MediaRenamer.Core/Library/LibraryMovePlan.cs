using MediaRenamer.Core.Renaming;

namespace MediaRenamer.Core.Library;

/// <summary>Where each file goes in the library, ready for the rename engine.</summary>
/// <param name="Jobs">The moves, with sidecars when they move too.</param>
/// <param name="AlreadyThere">Videos whose name is already taken in the library (whatever the choice for them).</param>
/// <param name="Skipped">Videos left where they are, because they are already there and the choice is Skip.</param>
/// <param name="Preview">The folder tree for the dialog.</param>
public sealed record LibraryMovePlan(
    IReadOnlyList<RenameJob> Jobs,
    IReadOnlyList<string> AlreadyThere,
    IReadOnlyList<string> Skipped,
    IReadOnlyList<PreviewLine> Preview);
