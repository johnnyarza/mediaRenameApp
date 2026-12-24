using MediaRenamer.Core.Renaming;

namespace MediaRenamer.App.Features.Rename.Result;

/// <summary>One file in the result table: its name before and after, what happened to it and, if it failed, why.</summary>
/// <param name="NewName">The name it got, or would have got.</param>
/// <param name="Details">A note on a done file ("already had this name") or the error; null when there is nothing to add.</param>
/// <param name="Hint">What to do about an error, or a note on a done file; null when there is nothing to add.</param>
/// <param name="Kind">Null for videos; "Subtitle" or "Info" for sidecars.</param>
/// <param name="Action">What the batch did: the label says "Renamed", "Moved" or "Put back".</param>
/// <param name="Unchanged">The file already had its name: it was only taken along to be moved ("Kept").</param>
public sealed record ResultRow(
    EntryState State, string NewName, string? Details, string? Hint, string? Kind, JournalAction Action = JournalAction.Rename, bool Unchanged = false)
{
    public string Label => State switch
    {
        EntryState.Done when Unchanged => "Kept",
        EntryState.Done => Action switch
        {
            JournalAction.Move => "Moved",
            JournalAction.Undo => "Put back",
            _ => "Renamed",
        },
        EntryState.Skipped => Action == JournalAction.Rename ? "Not renamed" : "Not moved",
        _ => "Failed",
    };

    /// <summary>The old name, the parts that changed marked.</summary>
    public IReadOnlyList<DiffPart> Before { get; init; } = [];

    /// <summary>The new name, the parts that changed marked.</summary>
    public IReadOnlyList<DiffPart> After { get; init; } = [];

    /// <summary>The old folder, when the file changed folders ("Torrents › Gotham.S01"); empty otherwise.</summary>
    public IReadOnlyList<DiffPart> BeforeFolder { get; init; } = [];

    /// <summary>The new folder, when the file changed folders ("TvShows › Gotham [tmdbid-60708]"); empty otherwise.</summary>
    public IReadOnlyList<DiffPart> AfterFolder { get; init; } = [];

    public bool ChangedFolder => AfterFolder.Count > 0;

    /// <summary>"Folder for both: Animes › Frieren" above the first row of a run of files that stayed in that folder.</summary>
    public string? FolderHeading { get; init; }

    public string? SourcePath { get; init; }

    public string? TargetPath { get; init; }
}
