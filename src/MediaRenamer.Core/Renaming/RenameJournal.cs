using MediaRenamer.Core.Library;

namespace MediaRenamer.Core.Renaming;

/// <summary>
/// The record of one rename batch, saved in the history folder before any file is touched and again after each phase.
/// It is how an interrupted batch is put right at the next start, and what undo will replay.
/// </summary>
public sealed class RenameJournal
{
    /// <summary>"20261220-193959-1a2b3c4d": sorts by time, and is the journal's file name.</summary>
    public required string Id { get; init; }

    public DateTimeOffset CreatedAt { get; init; }

    public JournalAction Action { get; init; }

    /// <summary>For an undo: the id of the batch it put back.</summary>
    public string? UndoOf { get; init; }

    /// <summary>The id of the undo batch that put this one back; null while it hasn't been undone.</summary>
    public string? UndoneBy { get; set; }

    public DateTimeOffset? FinishedAt { get; set; }

    public JournalState State { get; set; }

    public List<JournalEntry> Entries { get; init; } = [];

    /// <summary>
    /// For a move with "Delete the source folder": the folders that were not deleted, and why. Empty when every one went,
    /// or the option was off.
    /// </summary>
    public List<LeftFolder> FoldersLeft { get; set; } = [];

    /// <summary>
    /// Folders this batch created to put files in (library show and season folders), parents first. After an undo they
    /// are removed again when only leftovers are in them, so the library looks as it did.
    /// </summary>
    public List<string> CreatedFolders { get; set; } = [];
}
