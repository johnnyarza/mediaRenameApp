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
}
