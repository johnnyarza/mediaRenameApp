using System.Globalization;
using System.IO;
using MediaRenamer.App.Features.Rename.Result;
using MediaRenamer.Core.Renaming;

namespace MediaRenamer.App.Features.History;

/// <summary>One batch in the History list: what it did, when, and whether it can be undone.</summary>
public sealed class HistoryItem
{
    private RenameResult? _result;

    /// <param name="whyNotUndo">Null when the batch can be undone; otherwise why not.</param>
    public HistoryItem(RenameJournal journal, string? whyNotUndo)
    {
        Journal = journal;
        WhyNotUndo = whyNotUndo;

        var videos = journal.Entries.Where(e => !e.IsSidecar).ToList();
        var done = videos.Count(e => e.State == EntryState.Done);
        var files = done == 1 ? "1 file" : $"{done} files";
        var allUnchanged = done > 0 && videos.All(e => e.IsUnchanged);
        Title = journal.Action switch
        {
            JournalAction.Rename when allUnchanged => $"{files} already named, ready to move",
            JournalAction.Move => $"{files} moved into the library",
            JournalAction.Undo => $"Undo: {files} put back",
            JournalAction.TagFolder => done == 1 ? "TMDB id added to 1 folder" : $"TMDB id added to {done} folders",
            _ => $"{files} renamed",
        };

        var first = videos.FirstOrDefault(e => e.State == EntryState.Done) ?? videos.FirstOrDefault();
        Subtitle = first is null
            ? string.Empty
            : Path.GetFileName(first.TargetPath) + (videos.Count > 1 ? $" and {videos.Count - 1} more" : string.Empty);
        When = journal.CreatedAt.ToLocalTime().ToString("d MMM yyyy, HH:mm", CultureInfo.CurrentCulture);

        var failed = videos.Count - done;
        Status = journal.UndoneBy is not null ? "Undone"
            : journal.State == JournalState.Interrupted ? "Interrupted"
            : failed > 0 ? $"{failed} failed"
            : journal.FoldersLeft.Any(f => f.CameBack) ? "Folder came back"
            : journal.FoldersLeft.Count(f => f.IsProblem) is > 0 and var folders ? (folders == 1 ? "1 folder left" : $"{folders} folders left")
            : null;
        HasFolderAlert = FolderAlerts.HasAlert(journal);
    }

    public RenameJournal Journal { get; }

    public string Title { get; }

    /// <summary>"Show - S01E01 - Pilot.mkv and 5 more".</summary>
    public string Subtitle { get; }

    public string When { get; }

    /// <summary>"Undone", "2 failed", "1 folder left" (a source folder that couldn't be deleted); null when there is nothing to point out.</summary>
    public string? Status { get; }

    public string? WhyNotUndo { get; }

    /// <summary>A source folder to look at (couldn't be deleted, or came back): the status chip is a warning.</summary>
    public bool HasFolderAlert { get; }

    public bool CanUndo => WhyNotUndo is null;

    /// <summary>The details: the same summary the Rename screen shows after a batch.</summary>
    public RenameResult Result => _result ??= new RenameResult(Journal);
}
