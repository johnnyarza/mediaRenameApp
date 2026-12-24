namespace MediaRenamer.Core.Settings;

/// <summary>What to do when a file being moved into the library is already there.</summary>
public enum ExistingFileChoice
{
    /// <summary>Leave the file where it is; the library copy stays.</summary>
    Skip,

    /// <summary>The new file takes the place of the old one. The old one is kept as a backup (see <see cref="Renaming.RenameEngine"/>).</summary>
    Replace,

    /// <summary>Both stay: the new file gets " (2)" added to its name.</summary>
    KeepBoth,
}
