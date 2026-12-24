using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using MediaRenamer.Core.Planning;
using MediaRenamer.Core.Renaming;

namespace MediaRenamer.App.Features.Rename;

/// <summary>One file in the rename preview: its new name, status chip and whether it is included.</summary>
public sealed partial class RenameRow : ObservableObject
{
    private string? _conflict;
    private string? _note;

    public RenameRow(FileItem item, RenameGroup group)
    {
        Item = item;
        Group = group;
        _sidecarRows = SidecarRowsFor(null);
    }

    public FileItem Item { get; }

    public RenameGroup Group { get; }

    /// <summary>The planner's result before conflicts are checked; null while matching.</summary>
    public PlannedName? Plan { get; private set; }

    /// <summary>The episode the user picked in "Edit episode", which replaces what was read from the name.</summary>
    public EpisodeAssignment? Manual { get; set; }

    /// <summary>For music matched on MusicBrainz: the file's tags with its album track's title and numbers; null when no track fits.</summary>
    public Core.Music.MusicTags? AlbumTrack { get; set; }

    /// <summary>The album track was found by the file's tags; false when only its number or place in the folder did.</summary>
    public bool AlbumTrackIsSure { get; set; }

    /// <summary>
    /// For music matched on MusicBrainz, with Settings → Music → Write tags on: the tags that differ from MusicBrainz's,
    /// written with the rename. Null when there are none.
    /// </summary>
    public Core.Music.TagChange? TagChange { get; set; }

    /// <summary>The user said this file is not an episode.</summary>
    public bool IsSkipped { get; set; }

    /// <summary>The "prefer v2 / REPACK" rule has looked at this row (it only unticks a row once).</summary>
    public bool VersionChecked { get; set; }

    /// <summary>Unticked rows are not renamed.</summary>
    [ObservableProperty]
    private bool _isIncluded = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusLabel))]
    private RenameStatus? _status;

    [ObservableProperty]
    private string? _newName;

    [ObservableProperty]
    private string? _message;

    /// <summary>The "S · E" column: "1 · 6", "0 · 1", or "–".</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NumberText))]
    private string _episodeText = "–";

    /// <summary>The number on a file card: "S · E  1 · 6", or "Track 5" / "Disc 2 · Track 5" for music.</summary>
    public string NumberText => Item.IsMusic
        ? Plan?.Track is { Track: { } track } number
            ? number.Disc is { } disc ? $"Disc {disc} · Track {track}" : $"Track {track}"
            : "No track number"
        : $"S · E  {EpisodeText}";

    /// <summary>Subtitles and .nfo files, shown under the file with their new names.</summary>
    [ObservableProperty]
    private IReadOnlyList<SidecarRow> _sidecarRows;

    /// <summary>The full path the file would get; null while it has no new name.</summary>
    public string? TargetPath => NewName is null ? null : Path.Combine(Item.Folder, NewName);

    public string StatusLabel => Status switch
    {
        RenameStatus.Ready => "Ready",
        RenameStatus.Check => "Check",
        RenameStatus.Conflict => "Conflict",
        RenameStatus.NoMatch => "No match",
        _ => "…",
    };

    /// <summary>The file already has the name it would get (and is not in conflict): there is nothing to rename.</summary>
    public bool IsAlreadyNamed => IsIncluded && NewName is not null && Status is RenameStatus.Ready or RenameStatus.Check
        && string.Equals(NewName, Item.Name, StringComparison.Ordinal) && TagChange is null;

    /// <summary>True when the file can be renamed (or only its tags written): it has a new name and is not in conflict.</summary>
    public bool CanRename => IsIncluded && NewName is not null && Status is RenameStatus.Ready or RenameStatus.Check
        && (!string.Equals(NewName, Item.Name, StringComparison.Ordinal) || TagChange is not null);

    /// <summary>The file and its sidecars with their new paths, for the conflict check. Empty without a new name.</summary>
    public IEnumerable<(PlannedRename Rename, string? SidecarName)> PlannedRenames()
    {
        if (TargetPath is not { } target)
        {
            yield break;
        }

        yield return (new PlannedRename(Item.FullPath, target), null);
        foreach (var sidecar in Item.Sidecars)
        {
            yield return (new PlannedRename(sidecar.Path, sidecar.TargetFor(target)), Path.GetFileName(sidecar.Path));
        }
    }

    /// <summary>
    /// What the rename engine needs for this file. Only call when <see cref="CanRename"/> or <see cref="IsAlreadyNamed"/>
    /// is true; an already named file goes in the batch unchanged, to be moved into the library with the others.
    /// </summary>
    public RenameJob ToJob()
    {
        var target = TargetPath ?? throw new InvalidOperationException("The file has no new name.");
        var sidecars = Item.Sidecars
            .Select(s => new PlannedRename(s.Path, s.TargetFor(target)))
            .Where(s => !string.Equals(s.SourcePath, s.TargetPath, StringComparison.Ordinal))
            .ToList();
        return new RenameJob(new PlannedRename(Item.FullPath, target), sidecars, Tags: TagChange?.Write, TagsBefore: TagChange?.Restore);
    }

    /// <summary>Shows "Looking up…" while the group is being matched.</summary>
    public void ShowWaiting(string message)
    {
        Plan = null;
        _conflict = null;
        Status = null;
        NewName = null;
        Message = message;
        EpisodeText = "–";
    }

    /// <summary>A note that replaces the planner's message, such as why the row was unticked.</summary>
    public void SetNote(string? note)
    {
        _note = note;
        Refresh();
    }

    partial void OnNewNameChanged(string? value)
    {
        OnPropertyChanged(nameof(TargetPath));
        if (Item.Sidecars.Count > 0)
        {
            SidecarRows = SidecarRowsFor(value is null ? null : Path.Combine(Item.Folder, value));
        }
    }

    private IReadOnlyList<SidecarRow> SidecarRowsFor(string? target) =>
        [.. Item.Sidecars.Select(s => new SidecarRow(
            string.Equals(Path.GetExtension(s.Path), ".nfo", StringComparison.OrdinalIgnoreCase) ? "Info" : "Subtitle",
            Path.GetFileName(s.Path),
            target is null ? null : Path.GetFileName(s.TargetFor(target))))];

    partial void OnIsIncludedChanged(bool value)
    {
        if (value && _note is not null)
        {
            SetNote(null);
        }
    }

    public void ApplyPlan(PlannedName plan)
    {
        Plan = plan;
        _conflict = null;
        Refresh();
    }

    /// <summary>Marks or clears a conflict found across the whole batch.</summary>
    public void SetConflict(string? message)
    {
        if (_conflict != message)
        {
            _conflict = message;
            Refresh();
        }
    }

    private void Refresh()
    {
        if (Plan is null)
        {
            return;
        }

        if (IsSkipped)
        {
            Status = RenameStatus.NoMatch;
            NewName = null;
            Message = "Skipped: not an episode. Use Edit episode to change that.";
            EpisodeText = "–";
            return;
        }

        Status = _conflict is null ? Plan.Status : RenameStatus.Conflict;
        NewName = Plan.NewName;
        Message = _conflict ?? _note ?? Plan.Message;
        EpisodeText = (Plan.Episode, Plan.Track) switch
        {
            ({ } episode, _) => $"{episode.Season} · {string.Join("-", episode.Episodes)}",
            (_, { } track) => track.ToString(),
            _ => "–",
        };
    }
}
