using MediaRenamer.Core.Library;
using MediaRenamer.Core.Music;
using MediaRenamer.Core.Planning;

namespace MediaRenamer.Core.Renaming;

/// <summary>
/// Renames the files of a batch safely:
/// <list type="number">
/// <item>The journal is saved before any file is touched.</item>
/// <item>Phase 1 moves every file to a temporary name in its own folder; phase 2 moves it to its new name.
/// So swaps (A→B, B→A) and case-only renames work, and a file whose new name is taken goes back to its old name.</item>
/// <item>Nothing is ever overwritten. A file that fails keeps its original name; the others go on.</item>
/// </list>
/// Sidecars follow their video: when the video fails, they are left alone.
/// A job may ask to replace a file already at its new path: that file is then kept in a hidden
/// <see cref="BackupFolderName"/> folder next to it (on the same drive, so it is instant) until the journal is deleted.
/// Music tags a job carries are written once its file has its new name; Undo writes the old values back.
/// </summary>
public sealed class RenameEngine
{
    /// <summary>How long journals stay in the history folder (and replaced files in their backup folders).</summary>
    public static readonly TimeSpan HistoryRetention = TimeSpan.FromDays(90);

    /// <summary>
    /// Hidden folder that keeps replaced files, inside the folder they were replaced in. It holds a ".ignore" file
    /// so Jellyfin doesn't add the old copies to the library.
    /// </summary>
    public const string BackupFolderName = ".mediarenamer-replaced";

    private const string InterruptedError = "The rename was interrupted: the app closed before it finished.";
    private const string SkippedError = "Left as it was, because its video failed.";

    private readonly JournalStore _store;
    private readonly TimeProvider _time;
    private readonly IMusicTagWriter? _tags;

    public RenameEngine(JournalStore store, TimeProvider? time = null, IMusicTagWriter? tags = null)
    {
        _store = store;
        _time = time ?? TimeProvider.System;
        _tags = tags;
    }

    /// <summary>Creates the journal for <paramref name="jobs"/> and renames the files.</summary>
    /// <returns>The journal, with the state of each file.</returns>
    /// <exception cref="IOException">The journal couldn't be saved. No file was touched.</exception>
    /// <exception cref="UnauthorizedAccessException">The journal couldn't be saved. No file was touched.</exception>
    public RenameJournal Start(IReadOnlyList<RenameJob> jobs, JournalAction action = JournalAction.Rename) =>
        Start(jobs, action, undoOf: null);

    /// <summary>
    /// Puts the files of <paramref name="original"/> back where they were, as a new batch (so it is journaled and
    /// recovered like any other): each file goes from its new path back to its old one, then files it replaced in the
    /// library come back from their backup. Nothing is overwritten: a file whose old place is taken again fails.
    /// </summary>
    /// <returns>The undo batch. <paramref name="original"/> is marked as undone by it.</returns>
    /// <exception cref="IOException">The journal couldn't be saved. No file was touched.</exception>
    /// <exception cref="UnauthorizedAccessException">The journal couldn't be saved. No file was touched.</exception>
    public RenameJournal Undo(RenameJournal original)
    {
        var jobs = new List<RenameJob>();
        var restores = new List<RenameJob>();

        // A leftover set aside twice (Jellyfin wrote it again after the first clean-up) comes back once: the newest copy.
        var comparer = StringComparer.OrdinalIgnoreCase;
        var newestLeftovers = original.Entries
            .Where(e => e.IsLeftover && e.State == EntryState.Done)
            .GroupBy(e => e.SourcePath, comparer)
            .Select(g => g.Last())
            .ToHashSet();
        foreach (var job in original.Entries
            .Where(e => e.State == EntryState.Done && (!e.IsLeftover || newestLeftovers.Contains(e)))
            .GroupBy(e => e.Job))
        {
            var main = job.FirstOrDefault(e => !e.IsSidecar) ?? job.First();
            var sidecars = job.Where(e => e != main).Select(e => new PlannedRename(e.TargetPath, e.SourcePath)).ToList();
            jobs.Add(new RenameJob(
                new PlannedRename(main.TargetPath, main.SourcePath),
                sidecars,
                IsLeftover: main.IsLeftover,
                Tags: main.TagsWritten ? main.TagsBefore : null,
                TagsBefore: main.TagsWritten ? main.Tags : null));
            restores.AddRange(job.Where(e => e.BackupPath is not null).Select(e => new RenameJob(new PlannedRename(e.BackupPath!, e.TargetPath))));
        }

        // Backups come back only after the new files have left their place; if one couldn't leave, its backup fails too.
        var undo = Start([.. jobs, .. restores], JournalAction.Undo, original.Id);
        foreach (var restored in undo.Entries.Skip(undo.Entries.Count - restores.Count).Where(e => e.State == EntryState.Done))
        {
            DeleteEmptyBackupFolders(restored.SourcePath);
        }

        foreach (var leftover in undo.Entries.Where(e => e.IsLeftover && e.State == EntryState.Done))
        {
            DeleteEmptyBackupFolders(leftover.SourcePath);
        }

        original.UndoneBy = undo.Id;
        TrySave(original);
        return undo;
    }

    private RenameJournal Start(IReadOnlyList<RenameJob> jobs, JournalAction action, string? undoOf)
    {
        var now = _time.GetLocalNow();
        var journal = new RenameJournal
        {
            Id = $"{now:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..8]}",
            CreatedAt = now,
            Action = action,
            UndoOf = undoOf,
            State = JournalState.InProgress,
        };

        for (var job = 0; job < jobs.Count; job++)
        {
            var replace = jobs[job].ReplaceExisting;
            journal.Entries.Add(new JournalEntry
            {
                SourcePath = jobs[job].File.SourcePath,
                TargetPath = jobs[job].File.TargetPath,
                Job = job,
                IsSidecar = jobs[job].IsLeftover,
                IsLeftover = jobs[job].IsLeftover,
                ReplaceExisting = replace,
                Tags = jobs[job].Tags,
                TagsBefore = jobs[job].TagsBefore,
            });
            journal.Entries.AddRange(jobs[job].Sidecars.Select(s => new JournalEntry
            {
                SourcePath = s.SourcePath,
                TargetPath = s.TargetPath,
                Job = job,
                IsSidecar = true,
                ReplaceExisting = replace,
            }));
        }

        Run(journal);
        return journal;
    }

    /// <summary>Renames every file of the journal that isn't done yet: the first attempt, or "Retry failed".</summary>
    /// <exception cref="IOException">The journal couldn't be saved before starting. No file was touched.</exception>
    /// <exception cref="UnauthorizedAccessException">The journal couldn't be saved before starting. No file was touched.</exception>
    public void Run(RenameJournal journal)
    {
        foreach (var entry in journal.Entries.Where(e => e.State != EntryState.Done && e.IsUnchanged))
        {
            entry.State = EntryState.Done; // Already has its name: nothing to rename, it only goes along to be moved.
            entry.Error = null;
            entry.Hint = null;
        }

        var todo = journal.Entries.Where(e => e.State != EntryState.Done).ToList();
        foreach (var entry in todo)
        {
            entry.State = EntryState.Pending;
            entry.Error = null;
            entry.Hint = null;
            entry.TempPath = TempPathFor(entry.SourcePath);
        }

        journal.State = JournalState.InProgress;
        journal.FinishedAt = null;
        _store.Save(journal); // Before any file is touched: if this throws, nothing happened.

        var jobs = todo.GroupBy(e => e.Job).ToList();
        foreach (var job in jobs)
        {
            ToTemp(journal, job);
        }

        TrySave(journal);

        foreach (var job in jobs)
        {
            ToTarget(journal, job);
        }

        WriteTags(journal);
        journal.State = StateOf(journal);
        journal.FinishedAt = _time.GetLocalNow();
        TrySave(journal);
    }

    /// <summary>
    /// Writes the music tags of the files that have their new name (also on "Retry failed", for tags that failed before).
    /// A file whose tags can't be written stays renamed, with the reason in <see cref="JournalEntry.TagError"/>.
    /// </summary>
    private void WriteTags(RenameJournal journal)
    {
        foreach (var entry in journal.Entries.Where(e => e is { State: EntryState.Done, Tags: not null, TagsWritten: false }))
        {
            if (_tags is null)
            {
                entry.TagError = "Tags can't be written here.";
                continue;
            }

            try
            {
                _tags.Write(entry.TargetPath, entry.Tags!);
                entry.TagsWritten = true;
                entry.TagError = null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                entry.TagError = ex.Message;
            }
        }
    }

    /// <summary>
    /// Puts right the batches that were interrupted (the app closed or crashed in the middle): files left on
    /// temporary names go back to their original names, and replaced files whose replacement never arrived go back too.
    /// Then deletes journals older than <see cref="HistoryRetention"/>, with the files they kept as backups.
    /// Call once at startup.
    /// </summary>
    /// <returns>How many files were put back.</returns>
    public int RecoverInterrupted()
    {
        var putBack = 0;
        foreach (var journal in _store.LoadAll().Where(j => j.State == JournalState.InProgress))
        {
            putBack += Recover(journal);
        }

        foreach (var old in _store.DeleteOlderThan(_time.GetLocalNow() - HistoryRetention))
        {
            DeleteBackups(old);
        }

        return putBack;
    }

    /// <summary>Where a file replaced by <paramref name="entry"/> is kept: "…\Season 01\.mediarenamer-replaced\&lt;journal id&gt;\name.mkv".</summary>
    public static string BackupPathFor(RenameJournal journal, JournalEntry entry) =>
        Path.Combine(Path.GetDirectoryName(entry.TargetPath) ?? string.Empty, BackupFolderName, journal.Id, Path.GetFileName(entry.TargetPath));

    private int Recover(RenameJournal journal)
    {
        var putBack = 0;
        foreach (var entry in journal.Entries.Where(e => e.State is EntryState.Pending or EntryState.Moving))
        {
            // A replaced file whose replacement didn't arrive goes back first, so the library isn't left without it.
            var backup = BackupPathFor(journal, entry);
            if (entry.ReplaceExisting && File.Exists(backup))
            {
                if (File.Exists(entry.TargetPath))
                {
                    entry.BackupPath = backup;
                }
                else
                {
                    TryMove(backup, entry.TargetPath, out _);
                }
            }

            if (entry.TempPath.Length > 0 && Exists(entry.TempPath))
            {
                if (TryMove(entry.TempPath, entry.SourcePath, out _))
                {
                    putBack++;
                    Fail(entry, InterruptedError, "The file was put back to its original name.");
                }
                else
                {
                    Fail(entry, InterruptedError, $"The file is still called {Path.GetFileName(entry.TempPath)}: its original name is taken.");
                }
            }
            else if (!Exists(entry.SourcePath) && Exists(entry.TargetPath))
            {
                entry.State = EntryState.Done; // It got its new name before the journal was saved.
            }
            else
            {
                Fail(entry, InterruptedError, "The file kept its original name.");
            }
        }

        journal.State = JournalState.Interrupted;
        journal.FinishedAt ??= _time.GetLocalNow();
        TrySave(journal);
        return putBack;
    }

    /// <summary>A file, or a folder for <see cref="JournalAction.TagFolder"/>.</summary>
    private static bool Exists(string path) => File.Exists(path) || Directory.Exists(path);

    /// <summary>Phase 1: the video, then its sidecars, to temporary names.</summary>
    private static void ToTemp(RenameJournal journal, IGrouping<int, JournalEntry> job)
    {
        // On a retry the video may already be done; then only its sidecars are left. A job without a video (leftovers
        // put back by an undo) stands on its own.
        var video = job.FirstOrDefault(e => !e.IsSidecar);
        var videoDone = video is null && journal.Entries.Where(e => e.Job == job.Key && !e.IsSidecar).All(e => e.State == EntryState.Done);

        if (video is not null)
        {
            videoDone = MoveToTemp(video);
        }

        foreach (var sidecar in job.Where(e => e.IsSidecar))
        {
            if (videoDone)
            {
                MoveToTemp(sidecar);
            }
            else
            {
                Skip(sidecar);
            }
        }
    }

    /// <summary>Phase 2: from the temporary names to the new names, or back when that fails.</summary>
    private static void ToTarget(RenameJournal journal, IGrouping<int, JournalEntry> job)
    {
        var video = job.FirstOrDefault(e => !e.IsSidecar && e.State == EntryState.Moving);
        var videoFailed = video is not null && !MoveToTarget(journal, video);

        foreach (var sidecar in job.Where(e => e.IsSidecar && e.State == EntryState.Moving))
        {
            if (videoFailed)
            {
                Skip(sidecar);
                PutBack(sidecar);
            }
            else
            {
                MoveToTarget(journal, sidecar);
            }
        }
    }

    private static bool MoveToTemp(JournalEntry entry)
    {
        if (!TryMove(entry.SourcePath, entry.TempPath, out var error))
        {
            Fail(entry, error);
            return false;
        }

        entry.State = EntryState.Moving;
        return true;
    }

    private static bool MoveToTarget(RenameJournal journal, JournalEntry entry)
    {
        if (TryMoveToTarget(journal, entry, out var error))
        {
            entry.State = EntryState.Done;
            return true;
        }

        Fail(entry, error);
        PutBack(entry);
        return false;
    }

    /// <summary>Notes the folders on the way to <paramref name="folder"/> that don't exist yet, so an undo can remove them.</summary>
    private static void RecordNewFolders(RenameJournal journal, string folder)
    {
        var missing = new List<string>();
        for (var current = folder; current is { Length: > 0 } && !Directory.Exists(current); current = Path.GetDirectoryName(current))
        {
            missing.Add(current);
        }

        missing.Reverse();
        journal.CreatedFolders.AddRange(missing.Where(m => !journal.CreatedFolders.Contains(m, StringComparer.OrdinalIgnoreCase)));
    }

    private static bool TryMoveToTarget(RenameJournal journal, JournalEntry entry, out (string Error, string Hint) error)
    {
        string? backup = null;
        if (entry.ReplaceExisting && File.Exists(entry.TargetPath))
        {
            backup = BackupPathFor(journal, entry);
            if (!TryKeepAsBackup(entry.TargetPath, backup, out error))
            {
                return false;
            }
        }
        else if (File.Exists(entry.TargetPath) || Directory.Exists(entry.TargetPath))
        {
            // Checked here too, so the message is the same on every system (and nothing is ever overwritten).
            error = ("A file with the new name is already in the folder.", "Nothing was overwritten. Rename or remove that file, then choose Retry failed.");
            return false;
        }

        try
        {
            if (Path.GetDirectoryName(entry.TargetPath) is { Length: > 0 } folder)
            {
                RecordNewFolders(journal, folder);
                Directory.CreateDirectory(folder);
            }
        }
        catch (Exception ex) when (RenameErrors.IsExpected(ex))
        {
            error = RenameErrors.Describe(ex);
            return false;
        }

        if (TryMove(entry.TempPath, entry.TargetPath, out error))
        {
            entry.BackupPath = backup;
            return true;
        }

        if (backup is not null)
        {
            TryMove(backup, entry.TargetPath, out _); // The replacement failed: the old file goes back.
        }

        return false;
    }

    /// <summary>Moves a file about to be replaced into the hidden backup folder next to it.</summary>
    private static bool TryKeepAsBackup(string path, string backup, out (string Error, string Hint) error)
    {
        try
        {
            var backupRoot = Path.GetDirectoryName(backup)!;
            while (!string.Equals(Path.GetFileName(backupRoot), BackupFolderName, StringComparison.OrdinalIgnoreCase)
                && Path.GetDirectoryName(backupRoot) is { } parent)
            {
                backupRoot = parent; // Set-aside leftovers keep their sub-folders under the batch folder.
            }

            if (!Directory.Exists(backupRoot))
            {
                var created = Directory.CreateDirectory(backupRoot);
                created.Attributes |= FileAttributes.Hidden;
                File.WriteAllText(Path.Combine(backupRoot, ".ignore"), string.Empty); // Jellyfin skips folders holding a .ignore file.
            }

            Directory.CreateDirectory(Path.GetDirectoryName(backup)!);
        }
        catch (Exception ex) when (RenameErrors.IsExpected(ex))
        {
            error = RenameErrors.Describe(ex);
            return false;
        }

        return TryMove(path, backup, out error);
    }

    /// <summary>
    /// Sets aside the files left in <paramref name="files"/>' folders after their videos moved (Jellyfin's .nfo and pictures),
    /// so the folders can be removed: each goes to "&lt;baseFolder&gt;\.mediarenamer-replaced\&lt;batch id&gt;\&lt;path under baseFolder&gt;"
    /// and is added to <paramref name="journal"/>, so undoing the batch puts it back. Kept until the batch leaves History.
    /// </summary>
    /// <param name="baseFolder">A folder that stays (the library folder, or the parent of the removed folder).</param>
    /// <returns>True when every file was set aside.</returns>
    public bool SetAsideLeftovers(RenameJournal journal, string baseFolder, IReadOnlyList<string> files)
    {
        var allMoved = true;
        var job = journal.Entries.Count == 0 ? 0 : journal.Entries.Max(e => e.Job) + 1;

        // A later clean-up of the same folder (Jellyfin wrote tvshow.nfo there again) gets its own batch folder: the
        // first one already holds files by those names.
        var round = journal.Id;
        for (var n = 2; n < 100 && files.Any(f => IsTaken(Target(round, f))); n++)
        {
            round = $"{journal.Id}-{n}";
        }

        foreach (var file in files)
        {
            var entry = new JournalEntry
            {
                SourcePath = file,
                TargetPath = Target(round, file),
                Job = job++,
                IsSidecar = true,
                IsLeftover = true,
            };
            journal.Entries.Add(entry);
            if (TryKeepAsBackup(entry.SourcePath, entry.TargetPath, out var error))
            {
                entry.State = EntryState.Done;
            }
            else
            {
                Fail(entry, error);
                allMoved = false;
            }
        }

        TrySave(journal);
        return allMoved;

        string Target(string batchFolder, string file) =>
            Path.Combine(baseFolder, BackupFolderName, batchFolder, Path.GetRelativePath(baseFolder, file));

        bool IsTaken(string target) =>
            File.Exists(target) || journal.Entries.Any(e => e.IsLeftover && string.Equals(e.TargetPath, target, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Keeps what "Delete the source folder" left in the journal, for the result summary and History. A folder checked
    /// again replaces its old line; one deleted since loses it.
    /// </summary>
    /// <param name="checkedFolders">The folders this clean-up looked at (on a retry: the ones left last time).</param>
    /// <param name="cameBack">The folders were deleted before and are back (the second look): the ones left are marked so.</param>
    public void RecordFoldersLeft(RenameJournal journal, IEnumerable<string> checkedFolders, FolderCleanup cleanup, bool cameBack = false)
    {
        var comparer = StringComparer.OrdinalIgnoreCase;
        var gone = new HashSet<string>(checkedFolders.Concat(cleanup.Deleted).Select(f => f.TrimEnd('\\', '/')), comparer);
        var before = journal.FoldersLeft;
        var left = before.Where(f => !gone.Contains(f.Folder)).ToList();

        // A folder that came back stays marked when Try again leaves it again: only its going clears the warning.
        left.AddRange(cleanup.Left
            .Where(f => !left.Any(l => comparer.Equals(l.Folder, f.Folder)))
            .Select(f => f with { CameBack = cameBack || before.Any(b => b.CameBack && comparer.Equals(b.Folder, f.Folder)) }));
        journal.FoldersLeft = left;
        TrySave(journal);
    }

    /// <summary>
    /// Drops the folders left that are gone since (deleted in Explorer), so their warning goes too. Only when the folder
    /// above is there: a share that can't be reached says nothing about the folder.
    /// </summary>
    /// <returns>True when a line was dropped (the journal is saved).</returns>
    public bool ForgetFoldersGone(RenameJournal journal)
    {
        var left = journal.FoldersLeft
            .Where(f => Directory.Exists(f.Folder) || Path.GetDirectoryName(f.Folder) is not { } parent || !Directory.Exists(parent))
            .ToList();
        if (left.Count == journal.FoldersLeft.Count)
        {
            return false;
        }

        journal.FoldersLeft = left;
        TrySave(journal);
        return true;
    }

    /// <summary>Deletes the files a journal kept as backups (replaced files, set-aside leftovers), and backup folders left empty.</summary>
    private static void DeleteBackups(RenameJournal journal)
    {
        var leftovers = journal.Entries.Where(e => e.IsLeftover && IsInBackupFolder(e.TargetPath)).Select(e => e.TargetPath);
        foreach (var backup in journal.Entries.Select(e => e.BackupPath).OfType<string>().Concat(leftovers))
        {
            try
            {
                File.Delete(backup);
            }
            catch (Exception ex) when (RenameErrors.IsExpected(ex))
            {
                // A backup that can't be deleted now (offline share) is only disk space.
            }

            DeleteEmptyBackupFolders(backup);
        }
    }

    private static bool IsInBackupFolder(string path) =>
        path.Split(['\\', '/']).Contains(BackupFolderName, StringComparer.OrdinalIgnoreCase);

    /// <summary>Removes the batch folder of <paramref name="backup"/> and the hidden backup folder when nothing is left in them.</summary>
    private static void DeleteEmptyBackupFolders(string backup)
    {
        if (!IsInBackupFolder(backup))
        {
            return;
        }

        try
        {
            // The batch folder is the one right under the hidden backup folder; set-aside leftovers keep sub-folders in it.
            var batchFolder = Path.GetDirectoryName(backup)!;
            while (Path.GetDirectoryName(batchFolder) is { } parent && !string.Equals(Path.GetFileName(parent), BackupFolderName, StringComparison.OrdinalIgnoreCase))
            {
                batchFolder = parent;
            }

            if (Directory.Exists(batchFolder)
                && !Directory.EnumerateFiles(batchFolder, "*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0 }).Any())
            {
                Directory.Delete(batchFolder, recursive: true); // Only empty folders are left inside.
            }

            var backupRoot = Path.GetDirectoryName(batchFolder)!;
            if (Directory.Exists(backupRoot) && !Directory.EnumerateDirectories(backupRoot).Any())
            {
                Directory.Delete(backupRoot, recursive: true); // Only the .ignore file is left.
            }
        }
        catch (Exception ex) when (RenameErrors.IsExpected(ex))
        {
            // Empty folders left behind are harmless.
        }
    }

    /// <summary>
    /// Moves a file from its temporary name back to its original name. In the rare case its original name was
    /// taken meanwhile, the file stays on the temporary name and the entry's hint says so.
    /// </summary>
    private static void PutBack(JournalEntry entry)
    {
        if (!TryMove(entry.TempPath, entry.SourcePath, out _))
        {
            entry.State = EntryState.Failed;
            entry.Error ??= "The file couldn't be renamed.";
            entry.Hint = $"Its original name was taken meanwhile, so it is now called {Path.GetFileName(entry.TempPath)}.";
        }
    }

    /// <summary>Moves a file, or a whole folder (<see cref="JournalAction.TagFolder"/>); never over anything already there.</summary>
    private static bool TryMove(string from, string to, out (string Error, string Hint) error)
    {
        try
        {
            if (Directory.Exists(from))
            {
                if (Directory.Exists(to) || File.Exists(to))
                {
                    error = ("A folder with the new name is already there.", "Nothing was overwritten. Rename or remove that folder, then choose Retry failed.");
                    return false;
                }

                Directory.Move(from, to);
                error = default;
                return true;
            }

            File.Move(from, to, overwrite: false);
            error = default;
            return true;
        }
        catch (Exception ex) when (RenameErrors.IsExpected(ex))
        {
            error = RenameErrors.Describe(ex);
            return false;
        }
    }

    private static void Fail(JournalEntry entry, (string Error, string Hint) error) => Fail(entry, error.Error, error.Hint);

    private static void Fail(JournalEntry entry, string error, string hint)
    {
        entry.State = EntryState.Failed;
        entry.Error = error;
        entry.Hint = hint;
    }

    private static void Skip(JournalEntry entry)
    {
        entry.State = EntryState.Skipped;
        entry.Error = SkippedError;
        entry.Hint = null;
    }

    private static JournalState StateOf(RenameJournal journal)
    {
        var done = journal.Entries.Count(e => e.State == EntryState.Done);
        return done == journal.Entries.Count ? JournalState.Done
            : done == 0 ? JournalState.Failed
            : JournalState.PartlyDone;
    }

    /// <summary>A free name in the file's own folder, so phase 1 is a plain rename (never a copy to another drive).</summary>
    private static string TempPathFor(string sourcePath) =>
        Path.Combine(Path.GetDirectoryName(sourcePath) ?? string.Empty, $"~mr-{Guid.NewGuid():N}.tmp");

    /// <summary>
    /// Saves between and after the phases. A failure here must not stop the renames half-way (that would
    /// leave files on temporary names), so it is ignored: the journal saved at the start already lists every file.
    /// </summary>
    private void TrySave(RenameJournal journal)
    {
        try
        {
            _store.Save(journal);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
