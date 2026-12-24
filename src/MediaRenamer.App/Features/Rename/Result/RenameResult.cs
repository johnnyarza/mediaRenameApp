using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using MediaRenamer.Core.Renaming;

namespace MediaRenamer.App.Features.Rename.Result;

/// <summary>
/// What the result summary (screen D) shows after a rename or a move into the library: a message bar with the outcome,
/// and every file with its result, failures first. <see cref="Refresh"/> updates it after "Retry failed".
/// </summary>
public sealed partial class RenameResult : ObservableObject
{
    private readonly IReadOnlyList<string> _leftInPlace;

    /// <param name="jobRows">For a rename: the row of each job of the journal (by job number), to move the files afterwards.</param>
    /// <param name="leftInPlace">For a move: files not moved because they are already in the library.</param>
    public RenameResult(RenameJournal journal, IReadOnlyList<RenameRow>? jobRows = null, IReadOnlyList<string>? leftInPlace = null)
    {
        Journal = journal;
        JobRows = jobRows ?? [];
        _leftInPlace = leftInPlace ?? [];
        Refresh();
    }

    public RenameJournal Journal { get; }

    public IReadOnlyList<RenameRow> JobRows { get; }

    /// <summary>
    /// For a move made straight after a rename without asking (the watch folder's "Rename and move automatically"): that
    /// rename batch, which Undo puts back too, so the files get their old names in the download folder again.
    /// </summary>
    public RenameJournal? Renamed { get; init; }

    public bool IsMove => Journal.Action == JournalAction.Move;

    public bool IsUndo => Journal.Action == JournalAction.Undo;

    /// <summary>"Undo this rename" or "Undo this move"; an undo itself can't be undone.</summary>
    public string UndoButtonText => (IsMove, Renamed) switch
    {
        (true, not null) => "Undo this rename and move",
        (true, null) => "Undo this move",
        _ => "Undo this rename",
    };

    /// <summary>"renamed", "moved" or "put back".</summary>
    private string Past => Journal.Action switch
    {
        JournalAction.Move => "moved",
        JournalAction.Undo => "put back",
        _ => "renamed",
    };

    public ObservableCollection<ResultRow> Rows { get; } = [];

    /// <summary>Source folders the move didn't delete, the ones that failed first.</summary>
    public ObservableCollection<LeftFolderRow> FoldersLeft { get; } = [];

    [ObservableProperty]
    private bool _hasFoldersLeft;

    /// <summary>A folder should have gone but couldn't, so "Try again" is offered.</summary>
    [ObservableProperty]
    private bool _hasFolderProblems;

    /// <summary>"1 source folder couldn't be deleted." or "2 source folders were kept: they still hold other files."</summary>
    [ObservableProperty]
    private string _foldersLeftHeading = string.Empty;

    [ObservableProperty]
    private string _title = string.Empty;

    [ObservableProperty]
    private string _detail = string.Empty;

    [ObservableProperty]
    private ResultSeverity _severity;

    /// <summary>Some files weren't renamed, so "Retry failed" is offered.</summary>
    [ObservableProperty]
    private bool _hasFailures;

    /// <summary>Renamed files can still be moved into the library.</summary>
    [ObservableProperty]
    private bool _canMove;

    [ObservableProperty]
    private string _moveButtonText = string.Empty;

    public void Refresh()
    {
        var entries = Journal.Entries.Where(e => !e.IsLeftover).ToList(); // Leftovers only get a line in the detail.
        var leftovers = Journal.Entries.Count(e => e.IsLeftover && e.State == EntryState.Done);
        var videos = entries.Where(e => !e.IsSidecar).ToList();
        var done = videos.Count(e => e.State == EntryState.Done);
        var unchanged = videos.Count(e => e.State == EntryState.Done && e.IsUnchanged); // Already named, only to be moved.
        var failed = videos.Count - done;
        var doneJobs = videos.Where(e => e.State == EntryState.Done).Select(e => e.Job).ToHashSet();
        var extrasFailed = entries.Count(e => e.IsSidecar && e.State != EntryState.Done && doneJobs.Contains(e.Job));
        var extrasDone = entries.Count(e => e.IsSidecar && e.State == EntryState.Done);
        var verb = IsMove ? "moved into the library" : Past;
        var keptNote = Journal.Action switch
        {
            JournalAction.Move => "The files that failed are still where they were.",
            JournalAction.Undo => "The files that failed still have their new names.",
            _ => "The files that failed still have their original names.",
        };

        HasFailures = entries.Any(e => e.State != EntryState.Done);
        if (!HasFailures && unchanged > 0 && Journal.Action == JournalAction.Rename)
        {
            Severity = ResultSeverity.Success;
            Title = unchanged == done
                ? (done == 1 ? "The file already has its name." : $"All {done} files already have their names.")
                : $"{Files(done - unchanged)} renamed. {unchanged} already had {(unchanged == 1 ? "its name" : "their names")}.";
            Detail = done == 1 ? "It can be moved into the library." : "They can be moved into the library.";
        }
        else if (!HasFailures)
        {
            Severity = ResultSeverity.Success;
            Title = $"{Files(done)} {verb}.";
            Detail = extrasDone == 0
                ? Journal.Action switch
                {
                    JournalAction.Move => "Jellyfin finds them at its next library scan.",
                    JournalAction.Undo => "Every file is back where it was, with its old name.",
                    _ => "Every file has its new name.",
                }
                : $"{Extras(extrasDone)} {(extrasDone == 1 ? "was" : "were")} {Past} along with {(done == 1 ? "it" : "them")}.";
        }
        else if (done == 0)
        {
            Severity = ResultSeverity.Error;
            Title = videos.Count == 1 ? $"The file wasn't {Past}." : $"No files were {Past}.";
            Detail = "Nothing was changed or overwritten. The reasons are below.";
        }
        else if (failed == 0)
        {
            Severity = ResultSeverity.Warning;
            Title = $"{Files(done)} {verb}. {Extras(extrasFailed)} couldn't be {Past}.";
            Detail = "Nothing was overwritten. " + keptNote;
        }
        else
        {
            Severity = ResultSeverity.Warning;
            Title = $"{done} of {Files(videos.Count)} {verb}. {failed} failed.";
            Detail = "Nothing was overwritten. " + keptNote;
        }

        if (_leftInPlace.Count > 0)
        {
            Detail += _leftInPlace.Count == 1
                ? " 1 file was already in the library and stayed where it is."
                : $" {_leftInPlace.Count} files were already in the library and stayed where they are.";
            if (Severity == ResultSeverity.Error && done == 0 && videos.Count == 0)
            {
                Severity = ResultSeverity.Warning;
            }
        }

        if (leftovers > 0)
        {
            Detail += Journal.Action == JournalAction.Undo
                ? $" {Plural(leftovers, "leftover file")} (.nfo, pictures) went back into the old folders."
                : $" The old folders held only {Plural(leftovers, "leftover file")} (.nfo, pictures): they were removed, and History can put them back.";
        }

        var tagged = videos.Count(e => e.State == EntryState.Done && e.TagsWritten);
        var tagsFailed = videos.Count(e => e.State == EntryState.Done && e.TagError is not null);
        if (tagged > 0)
        {
            Detail += Journal.Action == JournalAction.Undo
                ? $" {Plural(tagged, "file")} got {(tagged == 1 ? "its" : "their")} old tags back."
                : $" {Plural(tagged, "file")} got MusicBrainz's tags.";
        }

        if (tagsFailed > 0)
        {
            // Retry failed writes them again.
            HasFailures = true;
            Severity = Severity == ResultSeverity.Error ? Severity : ResultSeverity.Warning;
            Detail += $" The tags of {Plural(tagsFailed, "file")} couldn't be written; the reasons are below.";
        }

        RefreshFoldersLeft();
        CanMove = Journal.Action == JournalAction.Rename && done > 0;
        MoveButtonText = done == 1 ? "Move 1 file into library…" : $"Move {done} files into library…";

        Rows.Clear();
        string? lastFolder = null;
        foreach (var path in _leftInPlace)
        {
            var name = Path.GetFileName(path);
            var folder = Path.GetDirectoryName(path);
            Rows.Add(new ResultRow(EntryState.Skipped, name, "Already in the library: left where it is.", null, null)
            {
                Before = [new DiffPart(name, false)],
                After = [new DiffPart(name, false)],
                FolderHeading = string.Equals(folder, lastFolder, StringComparison.OrdinalIgnoreCase) ? null : "Folder for both: " + NameDiff.ShortFolder(folder),
                SourcePath = path,
                TargetPath = path,
            });
            lastFolder = folder;
        }

        foreach (var entry in entries.OrderBy(e => Rank(e.State)))
        {
            var kind = entry.IsSidecar
                ? string.Equals(Path.GetExtension(entry.SourcePath), ".nfo", StringComparison.OrdinalIgnoreCase) ? "Info" : "Subtitle"
                : null;
            var details = entry.State == EntryState.Done
                ? entry.IsUnchanged && Journal.Action == JournalAction.Rename
                    ? entry.TagsWritten ? "Already had this name; tags written." : "Already had this name."
                    : null
                : entry.Error ?? "Not renamed.";
            if (entry.State == EntryState.Done && entry.TagError is { } tagError)
            {
                details = $"{details} Its tags couldn't be written: {tagError}".TrimStart();
            }
            var hint = entry.State == EntryState.Done
                ? entry.BackupPath is null ? null : "Replaced the file that was there; the old one is kept until this batch leaves History."
                : entry.Hint;

            var (before, after) = NameDiff.Compare(Path.GetFileName(entry.SourcePath), Path.GetFileName(entry.TargetPath));
            var fromFolder = Path.GetDirectoryName(entry.SourcePath);
            var toFolder = Path.GetDirectoryName(entry.TargetPath);
            var sameFolder = string.Equals(fromFolder, toFolder, StringComparison.OrdinalIgnoreCase);
            var (beforeFolder, afterFolder) = sameFolder
                ? ([], [])
                : NameDiff.Compare(NameDiff.ShortFolder(fromFolder), NameDiff.ShortFolder(toFolder));
            string? heading = null;
            if (sameFolder && !string.Equals(fromFolder, lastFolder, StringComparison.OrdinalIgnoreCase))
            {
                heading = "Folder for both: " + NameDiff.ShortFolder(fromFolder);
            }
            lastFolder = sameFolder ? fromFolder : null;

            Rows.Add(new ResultRow(
                entry.State, Path.GetFileName(entry.TargetPath), details, hint, kind, Journal.Action, entry.IsUnchanged && Journal.Action == JournalAction.Rename)
            {
                Before = before,
                After = after,
                BeforeFolder = beforeFolder,
                AfterFolder = afterFolder,
                FolderHeading = heading,
                SourcePath = entry.SourcePath,
                TargetPath = entry.TargetPath,
            });
        }
    }

    private void RefreshFoldersLeft()
    {
        var left = Journal.FoldersLeft;
        var problems = left.Count(f => f.IsProblem);
        var kept = left.Count - problems;
        HasFoldersLeft = left.Count > 0;
        HasFolderProblems = problems > 0;
        FoldersLeftHeading = problems == 0
            ? kept == 1 ? "1 source folder was kept: it still holds other files." : $"{kept} source folders were kept: they still hold other files."
            : (problems == 1 ? "1 source folder couldn't be deleted." : $"{problems} source folders couldn't be deleted.")
                + (kept == 0 ? string.Empty : kept == 1 ? " 1 more was kept on purpose." : $" {kept} more were kept on purpose.");
        if (problems > 0 && Severity == ResultSeverity.Success)
        {
            Severity = ResultSeverity.Warning; // The files are in; only the clean-up needs a look.
        }

        FoldersLeft.Clear();
        foreach (var folder in left.OrderBy(f => f.IsProblem ? 0 : 1))
        {
            FoldersLeft.Add(new LeftFolderRow(folder));
        }
    }

    private static int Rank(EntryState state) => state switch
    {
        EntryState.Done => 2,
        EntryState.Skipped => 1,
        _ => 0,
    };

    private static string Files(int count) => count == 1 ? "1 file" : $"{count} files";

    private static string Plural(int count, string noun) => count == 1 ? $"1 {noun}" : $"{count} {noun}s";

    private static string Extras(int count) => count == 1 ? "1 subtitle or info file" : $"{count} subtitle and info files";
}
