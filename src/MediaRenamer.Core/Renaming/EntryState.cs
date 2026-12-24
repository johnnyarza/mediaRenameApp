namespace MediaRenamer.Core.Renaming;

/// <summary>Where one file of a rename batch is.</summary>
public enum EntryState
{
    /// <summary>Not touched yet: the file has its original name.</summary>
    Pending,

    /// <summary>Moved to its temporary name, waiting for the second phase.</summary>
    Moving,

    /// <summary>Has its new name.</summary>
    Done,

    /// <summary>Couldn't be renamed: it has its original name, and <see cref="JournalEntry.Error"/> says why.</summary>
    Failed,

    /// <summary>A sidecar left alone because its video couldn't be renamed.</summary>
    Skipped,
}
