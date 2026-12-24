namespace MediaRenamer.Core.Renaming;

/// <summary>Whether a batch in History can be undone, and if not, why.</summary>
public static class UndoRules
{
    /// <param name="all">Every journal in History, to find later batches that moved the same files on.</param>
    /// <returns>Null when the batch can be undone; otherwise why not, for the user.</returns>
    public static string? WhyNot(RenameJournal journal, IEnumerable<RenameJournal> all)
    {
        if (journal.Action == JournalAction.Undo)
        {
            return "This batch put files back. Rename or move them again instead.";
        }

        if (journal.UndoneBy is not null)
        {
            return "Already undone.";
        }

        if (journal.State is JournalState.InProgress or JournalState.Interrupted)
        {
            return "This batch didn't finish.";
        }

        var targets = journal.Entries.Where(e => e.State == EntryState.Done).Select(e => e.TargetPath)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (targets.Count == 0)
        {
            return "No file was changed, so there is nothing to undo.";
        }

        // A later batch took these files further (renamed, then moved into the library): that one goes back first. After a
        // folder got its tag, a later batch that put files inside it goes back first too, or its paths would no longer be.
        var later = all
            .Where(j => j.Id != journal.Id && j.Action != JournalAction.Undo && j.UndoneBy is null && j.CreatedAt > journal.CreatedAt)
            .OrderBy(j => j.CreatedAt)
            .FirstOrDefault(j => j.Entries.Any(e => e.State == EntryState.Done
                && (targets.Contains(e.SourcePath) || (journal.Action == JournalAction.TagFolder && targets.Any(t => IsInside(e.TargetPath, t))))));
        return later is null
            ? null
            : journal.Action == JournalAction.TagFolder
                ? $"Undo the later {(later.Action == JournalAction.Move ? "move" : "rename")} of {later.CreatedAt:d MMM, HH:mm} first: it put files into this folder."
                : $"Undo the later {(later.Action == JournalAction.Move ? "move" : "rename")} of {later.CreatedAt:d MMM, HH:mm} first: it took these files further.";
    }

    private static bool IsInside(string path, string folder) =>
        path.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
}
