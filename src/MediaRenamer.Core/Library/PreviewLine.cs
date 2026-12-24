namespace MediaRenamer.Core.Library;

/// <summary>One line of the folder tree in the "Move into library?" dialog.</summary>
/// <param name="Prefix">The tree drawing before the name: "   ├─ ".</param>
/// <param name="Name">A folder (ending in "\"), a file, or "… 3 more".</param>
/// <param name="IsNewFolder">The folder will be created; the dialog marks it.</param>
public sealed record PreviewLine(string Prefix, string Name, bool IsNewFolder = false);
