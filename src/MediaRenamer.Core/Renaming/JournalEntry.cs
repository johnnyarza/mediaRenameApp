using System.Text.Json.Serialization;
using MediaRenamer.Core.Music;

namespace MediaRenamer.Core.Renaming;

/// <summary>One file of a rename batch: where it was, where it goes, and how far it got.</summary>
public sealed class JournalEntry
{
    public required string SourcePath { get; init; }

    public required string TargetPath { get; init; }

    /// <summary>The name the file has between the two phases, in the source folder. A new one for each attempt.</summary>
    public string TempPath { get; set; } = string.Empty;

    /// <summary>A video and its sidecars share this number.</summary>
    public int Job { get; init; }

    public bool IsSidecar { get; init; }

    /// <summary>
    /// The file already had its new name: it is in the batch only so it can be moved into the library with the others.
    /// The engine marks it done without touching it.
    /// </summary>
    [JsonIgnore]
    public bool IsUnchanged => string.Equals(SourcePath, TargetPath, StringComparison.Ordinal);

    /// <summary>
    /// A file left in a source folder after its videos moved (Jellyfin's .nfo and pictures), set aside in the hidden backup
    /// folder so the folder could be removed. Also a sidecar, so it isn't counted as a video. Undo puts it back.
    /// </summary>
    public bool IsLeftover { get; init; }

    /// <summary>A file already at <see cref="TargetPath"/> is replaced (kept at <see cref="BackupPath"/>) instead of failing.</summary>
    public bool ReplaceExisting { get; init; }

    /// <summary>Where the file this one replaced was kept; null when nothing was replaced. Undo puts it back.</summary>
    public string? BackupPath { get; set; }

    /// <summary>For music matched on MusicBrainz: tags written once the file has its new name; null for none.</summary>
    public TagEdit? Tags { get; init; }

    /// <summary>The file's tags before <see cref="Tags"/> were written, for Undo.</summary>
    public TagEdit? TagsBefore { get; init; }

    /// <summary><see cref="Tags"/> were written. Undo writes <see cref="TagsBefore"/> back only then.</summary>
    public bool TagsWritten { get; set; }

    /// <summary>Why the tags couldn't be written; the file itself was renamed.</summary>
    public string? TagError { get; set; }

    public EntryState State { get; set; }

    /// <summary>What went wrong, for the result summary: "The file is open in another program."</summary>
    public string? Error { get; set; }

    /// <summary>What the user can do about it: "Close the program using it, then choose Retry failed."</summary>
    public string? Hint { get; set; }
}
