using MediaRenamer.Core.Settings;

namespace MediaRenamer.Core.Library;

/// <summary>The choices of the "Move into library?" dialog that change where files go.</summary>
public sealed record LibraryMoveOptions(bool MoveSidecars = true, ExistingFileChoice IfFileExists = ExistingFileChoice.Skip);
