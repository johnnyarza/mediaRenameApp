using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaRenamer.Core.Library;
using MediaRenamer.Core.Planning;
using MediaRenamer.Core.Settings;
using MediaRenamer.Core.Tracking;

namespace MediaRenamer.App.Features.Rename.Move;

/// <summary>
/// The "Move into library?" dialog (screen 5): the library folder of each kind in the batch, a preview of the folders the
/// files go into, and what to do with subtitles, existing files and the source folder. The preview is worked out off the
/// UI thread, because the library is often on a network share.
/// </summary>
public sealed partial class MoveToLibraryViewModel : ObservableObject
{
    private static readonly TimeSpan PreviewDelay = TimeSpan.FromMilliseconds(300);

    private readonly IReadOnlyList<LibraryItem> _items;
    private readonly TrackerLink? _tracker;
    private int _previewVersion;

    /// <param name="trackerNotes">The notes about shows and movies added by hand on the tracker, when they come.</param>
    /// <param name="tracker">How the link to the tracker stands, for the note about a missing connection.</param>
    /// <param name="watchFolders">Settings → Watch folder: files from there never have their source folder deleted.</param>
    /// <remarks>Files right in a library folder (from Settings) have no source folder to delete either.</remarks>
    public MoveToLibraryViewModel(
        IReadOnlyList<LibraryItem> items,
        LibrarySettings library,
        Task<IReadOnlyList<string>>? trackerNotes = null,
        TrackerLink? tracker = null,
        IReadOnlyList<string>? watchFolders = null)
    {
        _items = items;
        _tracker = tracker;
        var roots = LibraryItems.RootsFrom(library);
        foreach (var kind in Enum.GetValues<LibraryKind>().Where(k => items.Any(i => i.Kind == k)))
        {
            Folders.Add(new LibraryFolderRow(kind, roots[kind], UpdatePreview));
        }

        _moveSidecars = library.MoveSidecars;
        KeepReason = KeptSources.Why(items, watchFolders ?? [], roots.Values.OfType<string>());
        _deleteEmptySourceFolders = library.DeleteEmptySourceFolders && KeepReason is null;
        _ifFileExists = library.IfFileExists;
        HasSidecars = items.Any(i => i.SidecarPaths.Count > 0);
        Heading = items.Count == 1 ? "1 file renamed" : $"{items.Count} files renamed";
        UpdatePreview();
        ShowTrackerNotes(trackerNotes);
        ShowConnectionNote();
    }

    /// <summary>"5 files renamed", the green line above the folders.</summary>
    public string Heading { get; }

    public ObservableCollection<LibraryFolderRow> Folders { get; } = [];

    /// <summary>The folder tree: where each file goes, new folders marked.</summary>
    [ObservableProperty]
    private IReadOnlyList<PreviewLine> _preview = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanMove))]
    private bool _isWorkingOut = true;

    /// <summary>Why the files can't be moved yet: a folder isn't set or can't be reached.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanMove))]
    private string? _problem;

    /// <summary>Shown in place of the folder tree: <see cref="Problem"/>, or why nothing would be moved.</summary>
    [ObservableProperty]
    private string? _treeMessage;

    /// <summary>"2 files are already in the library." Shown above the choice of what to do with them.</summary>
    [ObservableProperty]
    private string? _alreadyThereNote;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanMove))]
    private int _moveCount;

    [ObservableProperty]
    private string _moveButtonText = "Move";

    public bool CanMove => !IsWorkingOut && Problem is null && (MoveCount > 0 || (TagFolders && UntaggedFolders.Count > 0));

    /// <summary>Show or movie folders already in the library without an id tag, that the files go into.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanMove), nameof(HasUntaggedFolders), nameof(UntaggedFoldersText))]
    private IReadOnlyList<PlannedRename> _untaggedFolders = [];

    public bool HasUntaggedFolders => UntaggedFolders.Count > 0;

    /// <summary>"Gotham → Gotham [tmdbid-60708]", one line per folder.</summary>
    public string UntaggedFoldersText => string.Join(
        Environment.NewLine, UntaggedFolders.Select(f => $"{Path.GetFileName(f.SourcePath)} \u2192 {Path.GetFileName(f.TargetPath)}"));

    /// <summary>"Add the id tag to the folder name": off unless chosen, as it renames a folder Jellyfin already knows.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanMove))]
    private bool _tagFolders;

    partial void OnTagFoldersChanged(bool value) => UpdateButtonText();

    private void UpdateButtonText() => MoveButtonText = MoveCount switch
    {
        0 when TagFolders => UntaggedFolders.Count == 1 ? "Rename the folder" : "Rename the folders",
        1 => "Move 1 file",
        _ => $"Move {MoveCount} files",
    };

    /// <summary>The "Move subtitles and .nfo files too" option is only shown when there are some.</summary>
    public bool HasSidecars { get; }

    [ObservableProperty]
    private bool _moveSidecars;

    [ObservableProperty]
    private bool _deleteEmptySourceFolders;

    /// <summary>
    /// Why "Delete the source folder" is off and can't be turned on (files from the watch folder, or right in a library
    /// folder); null when it can be.
    /// </summary>
    public string? KeepReason { get; }

    public bool CanDeleteSourceFolders => KeepReason is null;

    [ObservableProperty]
    private ExistingFileChoice _ifFileExists;

    /// <summary>Make this answer the default (Settings → After renaming) and stop asking.</summary>
    [ObservableProperty]
    private bool _remember;

    /// <summary>"Angel (1999) is already on your tracker (added by hand…)": one per show or movie, under the folder tree.</summary>
    [ObservableProperty]
    private IReadOnlyList<string> _trackerNotes = [];

    /// <summary>"Can't reach the tracker server, so…": why shows added by hand and watched episodes aren't checked.</summary>
    [ObservableProperty]
    private string? _connectionNote;

    /// <summary>"Don't remind me" is offered when no tracker is set up at all (someone who only uses the renamer).</summary>
    [ObservableProperty]
    private bool _canDismissConnectionNote;

    partial void OnMoveSidecarsChanged(bool value) => UpdatePreview();

    private async void ShowConnectionNote()
    {
        if (_tracker is null)
        {
            return;
        }

        var health = await _tracker.Health;
        if (health == TrackerHealth.NotSetUp && !_tracker.RemindWhenNotSetUp)
        {
            return;
        }

        ConnectionNote = TrackerHealthText.MoveNote(health);
        CanDismissConnectionNote = health == TrackerHealth.NotSetUp;
    }

    [RelayCommand]
    private void DontRemind()
    {
        _tracker?.DontRemind();
        ConnectionNote = null;
    }

    // The tracker answers after the dialog opens (or not at all); the notes appear when it does.
    private async void ShowTrackerNotes(Task<IReadOnlyList<string>>? notes)
    {
        if (notes is not null)
        {
            TrackerNotes = await notes;
        }
    }

    partial void OnIfFileExistsChanged(ExistingFileChoice value) => UpdatePreview();

    public MoveDialogResult GetResult(bool move) => new(
        move,
        Folders.ToDictionary(f => f.Kind, f => f.CleanPath),
        Options,
        DeleteEmptySourceFolders && CanDeleteSourceFolders,
        Remember,
        !CanDeleteSourceFolders)
    {
        TagFolders = TagFolders ? UntaggedFolders : [],
    };

    private LibraryMoveOptions Options => new(MoveSidecars, IfFileExists);

    /// <summary>Works the preview out again shortly after the last change (typing a folder path changes it on every key).</summary>
    private async void UpdatePreview()
    {
        var version = ++_previewVersion;
        IsWorkingOut = true;
        await Task.Delay(PreviewDelay);
        if (version != _previewVersion)
        {
            return;
        }

        var roots = Folders.ToDictionary(f => f.Kind, f => f.CleanPath);
        var options = Options;
        var (problem, plan) = await Task.Run(() => WorkOut(_items, roots, options));
        if (version != _previewVersion)
        {
            return;
        }

        Problem = problem;
        TreeMessage = problem ?? (plan is { Jobs.Count: 0 } ? "Nothing to move: the files are already there. Choose Keep both or Replace it below to move them anyway." : null);
        Preview = plan?.Preview ?? [];
        MoveCount = plan?.Jobs.Count ?? 0;
        UntaggedFolders = plan?.UntaggedFolders ?? [];
        UpdateButtonText();
        var already = plan?.AlreadyThere.Count ?? 0;
        AlreadyThereNote = already switch
        {
            0 => null,
            _ when already == _items.Count && IfFileExists == ExistingFileChoice.Skip => "Every file is already in the library.",
            1 => "1 file is already in the library.",
            _ => $"{already} files are already in the library.",
        };
        IsWorkingOut = false;
    }

    private static (string? Problem, LibraryMovePlan? Plan) WorkOut(
        IReadOnlyList<LibraryItem> items,
        Dictionary<LibraryKind, string> roots,
        LibraryMoveOptions options)
    {
        foreach (var (kind, root) in roots)
        {
            var label = kind switch
            {
                LibraryKind.Anime => "anime",
                LibraryKind.Movies => "movies",
                LibraryKind.Music => "music",
                _ => "TV",
            };
            if (root.Length == 0)
            {
                return ($"Choose the {label} library folder.", null);
            }

            if (!Path.IsPathFullyQualified(root))
            {
                return ($"The {label} library folder must be a full path, such as E:\\Media\\TV Shows or \\\\server\\Media.", null);
            }

            if (!Directory.Exists(root))
            {
                return ($"The {label} library folder can't be found: {root}. Check the path, or that the server is on.", null);
            }
        }

        try
        {
            return (null, LibraryMovePlanner.Plan(items, roots, options, new LibraryDisk()));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return ($"The library couldn't be read: {ex.Message}", null);
        }
    }
}
