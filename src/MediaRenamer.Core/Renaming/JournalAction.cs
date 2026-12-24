namespace MediaRenamer.Core.Renaming;

/// <summary>What a batch did, for the result summary and History.</summary>
public enum JournalAction
{
    /// <summary>Files got new names in their own folders.</summary>
    Rename,

    /// <summary>Files were moved into the library.</summary>
    Move,

    /// <summary>Files of an earlier batch were put back (<see cref="RenameJournal.UndoOf"/>).</summary>
    Undo,

    /// <summary>
    /// Show or movie folders already in the library got their id tag ("Gotham" became "Gotham [tmdbid-1860]"). The entries
    /// are folders, renamed whole like files.
    /// </summary>
    TagFolder,
}
