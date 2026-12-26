using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Data;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaRenamer.App.Features.History;
using MediaRenamer.App.Features.Rename.Move;
using MediaRenamer.App.Features.Rename.Result;
using MediaRenamer.App.Services.Layout;
using MediaRenamer.App.Services.Tracker;
using MediaRenamer.App.Shared;
using MediaRenamer.Core.Files;
using MediaRenamer.Core.Library;
using MediaRenamer.Core.Matching;
using MediaRenamer.Core.Metadata;
using MediaRenamer.Core.Music;
using MediaRenamer.Core.Parsing;
using MediaRenamer.Core.Planning;
using MediaRenamer.Core.Renaming;
using MediaRenamer.Core.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;
using Wpf.Ui;
using Wpf.Ui.Controls;

namespace MediaRenamer.App.Features.Rename;

/// <summary>
/// The rename workspace: files grouped by show or movie, each group matched to TMDB, and a preview of
/// every new name with its status. After renaming, the result summary takes the table's place.
/// </summary>
public sealed partial class RenameViewModel : ObservableObject
{
    /// <summary>The DI key of the Watch folder page's list.</summary>
    public const string WatchKey = "watch";

    private readonly SettingsService _settings;
    private readonly ISnackbarService _snackbar;
    private readonly RenameMatcher _matcher;
    private readonly RenameDialogs _dialogs;
    private readonly LayoutService _layout;
    private readonly RenameEngine _engine;
    private readonly JournalStore _store;
    private readonly HistoryViewModel _history;
    private readonly INavigationService _navigation;
    private readonly TrackerNotifier _notifier;
    private readonly SourceFolderCleanup _cleanup;
    private readonly RenameLists _lists;
    private readonly IMusicTagReader _tags;
    private readonly Dictionary<string, RenameGroup> _groupsByKey = [];
    private CancellationTokenSource _batch = new();
    private NamingSettings _naming;
    private bool _conflictUpdateQueued;
    private int _conflictVersion;

    private readonly ILogger<RenameViewModel> _log;

    public RenameViewModel(
        SettingsService settings,
        ISnackbarService snackbar,
        RenameMatcher matcher,
        RenameDialogs dialogs,
        LayoutService layout,
        RenameEngine engine,
        JournalStore store,
        HistoryViewModel history,
        INavigationService navigation,
        TrackerNotifier notifier,
        SourceFolderCleanup cleanup,
        RenameLists lists,
        IMusicTagReader tags,
        RenameListKind kind,
        WatchFolderCheck watchCheck,
        ILogger<RenameViewModel> log)
    {
        Kind = kind;
        WatchCheck = watchCheck;
        _log = log;
        _tags = tags;
        _lists = lists;
        lists.Add(this);
        _summary = EmptySummary;
        _cleanup = cleanup;
        _cleanup.Rechecked += journal =>
        {
            // Folders Jellyfin made again were removed later: the summary on screen shows it.
            if (Result?.Journal == journal)
            {
                Result.Refresh();
            }
        };
        _store = store;
        _history = history;
        _navigation = navigation;
        _notifier = notifier;
        _settings = settings;
        _snackbar = snackbar;
        _matcher = matcher;
        _dialogs = dialogs;
        _layout = layout;
        _engine = engine;
        _naming = settings.Current.Naming;
        _includeSubfolders = settings.Current.IncludeSubfolders;

        RowsView = new ListCollectionView(Rows) { Filter = MatchesFilter, CustomSort = new RenameRowOrder() };
        RowsView.GroupDescriptions.Add(new PropertyGroupDescription(nameof(RenameRow.Group)));

        Rows.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(HasFiles));
            OnPropertyChanged(nameof(ShowWorkspace));
            OnPropertyChanged(nameof(ShowEmptyState));
            OnPropertyChanged(nameof(ShowDropArea));
            OnPropertyChanged(nameof(ShowWatchEmpty));
            if (Rows.Count == 0)
            {
                HasUnseen = false;
            }

            RefreshCounts();
        };
        settings.Changed += OnSettingsChanged;
        settings.Changed += (_, _) => OnPropertyChanged(nameof(WatchEmptyText));
        layout.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(LayoutService.Breakpoint))
            {
                OnPropertyChanged(nameof(IsWide));
                OnPropertyChanged(nameof(IsCompact));
            }
        };
    }

    /// <summary>Every file, flat. The page shows <see cref="RowsView"/>: grouped, sorted and filtered.</summary>
    public ObservableCollection<RenameRow> Rows { get; } = [];

    public ListCollectionView RowsView { get; }

    public ObservableCollection<RenameGroup> Groups { get; } = [];

    public IReadOnlyList<Choice<ShowNumbering>> NumberingChoices { get; } =
    [
        new(ShowNumbering.ConvertToSeason, "Convert to seasons"),
        new(ShowNumbering.KeepAbsolute, "Keep absolute numbers"),
        new(ShowNumbering.NotChosen, "Choose numbering…"),
    ];

    public bool HasFiles => Rows.Count > 0;

    /// <summary>The table, toolbar and action bar: there are files, and no result summary in front of them.</summary>
    public bool ShowWorkspace => HasFiles && Result is null;

    /// <summary>The drop area: no files and no result summary.</summary>
    public bool ShowEmptyState => !HasFiles && Result is null;

    /// <summary>The Rename page's list, or the Watch folder page's.</summary>
    public RenameListKind Kind { get; }

    /// <summary>The Rename page: files are added by dropping or choosing them.</summary>
    public bool IsManualList => Kind == RenameListKind.Manual;

    /// <summary>"Check now", shown on the Watch folder page only.</summary>
    public WatchFolderCheck WatchCheck { get; }

    public string PageTitle => IsManualList ? "Rename" : "Watch folder";

    private string EmptySummary => IsManualList ? "Add TV episodes, anime or movies to get started." : "Finished downloads from the watched folders.";

    /// <summary>The Rename page's empty state: the drop area.</summary>
    public bool ShowDropArea => ShowEmptyState && IsManualList;

    /// <summary>The Watch folder page's empty state: what is watched.</summary>
    public bool ShowWatchEmpty => ShowEmptyState && !IsManualList;

    public string WatchEmptyText => _settings.Current.Watch switch
    {
        { Enabled: false } => "The watch folder is off. Turn it on in Settings, and finished downloads show up here, matched and ready to check.",
        { Folders.Count: 0 } => "No folder is watched yet. Add one in Settings, and finished downloads show up here, matched and ready to check.",
        { Folders: var folders } => $"Watching {string.Join(", ", folders)}. Finished downloads show up here, matched and ready to check. Nothing is renamed until you press Rename.",
    };

    /// <summary>The Watch folder page has files added since it was last open: the dot in the side panel.</summary>
    [ObservableProperty]
    private bool _hasUnseen;

    /// <summary>Whether the page is on screen; set by the page.</summary>
    public bool IsShown
    {
        get;
        set
        {
            field = value;
            if (value)
            {
                HasUnseen = false;
            }
        }
    }

    // This list, or the other one, is renaming: the rename buttons wait.
    private bool Blocked => IsRenaming || _lists.OthersRenaming(this);

    partial void OnIsRenamingChanged(bool value) => _lists.RenamingChanged(this);

    /// <summary>The other list started or finished renaming.</summary>
    internal void RefreshCommands()
    {
        RenameCommand.NotifyCanExecuteChanged();
        RetryFailedCommand.NotifyCanExecuteChanged();
        RetryFolderCleanupCommand.NotifyCanExecuteChanged();
        MoveToLibraryCommand.NotifyCanExecuteChanged();
        UndoCommand.NotifyCanExecuteChanged();
    }

    /// <summary>The side panel is shown next to the table only in wide windows.</summary>
    public bool IsWide => _layout.Breakpoint == LayoutBreakpoint.Wide;

    /// <summary>Narrow windows: the files are shown as cards instead of table rows.</summary>
    public bool IsCompact => _layout.Breakpoint == LayoutBreakpoint.Compact;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private bool _includeSubfolders;

    [ObservableProperty]
    private string _filterText = string.Empty;

    [ObservableProperty]
    private RenameRow? _selectedRow;

    /// <summary>The group shown in the side panel.</summary>
    [ObservableProperty]
    private RenameGroup? _selectedGroup;

    [ObservableProperty]
    private string _summary = "Add TV episodes, anime or movies to get started.";

    [ObservableProperty]
    private int _readyCount;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ShowNextCommand))]
    private int _checkCount;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ShowNextCommand))]
    private int _conflictCount;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ShowNextCommand))]
    private int _noMatchCount;

    /// <summary>Asks the page to scroll a row into view (a count chip was clicked).</summary>
    public event EventHandler<RenameRow>? RevealRequested;

    /// <summary>
    /// A count chip: selects the next file with that status after the selected one (round again at the end), opens its
    /// group and scrolls to it. A search that hides all of them is cleared.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanShowNext))]
    private void ShowNext(RenameStatus status)
    {
        bool Wanted(RenameRow r) => r.IsIncluded && r.Status == status;
        var shown = RowsView.Cast<RenameRow>().ToList();
        if (!shown.Any(Wanted) && FilterText.Length > 0)
        {
            FilterText = string.Empty;
            shown = [.. RowsView.Cast<RenameRow>()];
        }

        var from = SelectedRow is { } selected ? shown.IndexOf(selected) : -1;
        var next = shown.Skip(from + 1).FirstOrDefault(Wanted) ?? shown.FirstOrDefault(Wanted);
        if (next is null)
        {
            return;
        }

        next.Group.IsExpanded = true;
        SelectedRow = next;
        RevealRequested?.Invoke(this, next);
    }

    private bool CanShowNext(RenameStatus status) => status switch
    {
        RenameStatus.Check => CheckCount > 0,
        RenameStatus.Conflict => ConflictCount > 0,
        RenameStatus.NoMatch => NoMatchCount > 0,
        _ => ReadyCount > 0,
    };

    /// <summary>The column heading last clicked; None is the order the files came in.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusSortGlyph), nameof(OriginalSortGlyph), nameof(NewNameSortGlyph), nameof(NumberSortGlyph))]
    private RenameSortColumn _sortColumn;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusSortGlyph), nameof(OriginalSortGlyph), nameof(NewNameSortGlyph), nameof(NumberSortGlyph))]
    private bool _sortDescending;

    public string StatusSortGlyph => SortGlyph(RenameSortColumn.Status);

    public string OriginalSortGlyph => SortGlyph(RenameSortColumn.Original);

    public string NewNameSortGlyph => SortGlyph(RenameSortColumn.NewName);

    public string NumberSortGlyph => SortGlyph(RenameSortColumn.Number);

    /// <summary>A column heading: sorts by it, the other way round on a second click.</summary>
    [RelayCommand]
    private void SortBy(RenameSortColumn column)
    {
        SortDescending = SortColumn == column && !SortDescending;
        SortColumn = column;
        ApplySort();
    }

    /// <summary>
    /// Sorts by the chosen column. Only on a click: rows don't jump about while files are worked out or left out; files
    /// added later go to their place.
    /// </summary>
    private void ApplySort() => RowsView.CustomSort = new RenameRowOrder(SortColumn, SortDescending);

    private string SortGlyph(RenameSortColumn column) => SortColumn != column ? string.Empty : SortDescending ? "▼" : "▲";

    [ObservableProperty]
    private string _renameButtonText = "Rename";

    [ObservableProperty]
    private bool _allExpanded = true;

    /// <summary>Files are being renamed: the workspace is locked until it's done.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RenameCommand), nameof(RetryFailedCommand), nameof(RetryFolderCleanupCommand), nameof(MoveToLibraryCommand), nameof(UndoCommand))]
    private bool _isRenaming;

    /// <summary>"Renaming…" or "Moving into the library…", under the progress ring.</summary>
    [ObservableProperty]
    private string _busyText = "Renaming…";

    /// <summary>The result summary of the last rename (screen D); null while the workspace is shown.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowWorkspace), nameof(ShowEmptyState), nameof(ShowDropArea), nameof(ShowWatchEmpty))]
    [NotifyCanExecuteChangedFor(nameof(RetryFailedCommand), nameof(RetryFolderCleanupCommand), nameof(MoveToLibraryCommand), nameof(UndoCommand), nameof(ViewInHistoryCommand))]
    private RenameResult? _result;

    partial void OnIncludeSubfoldersChanged(bool value) =>
        _settings.Update(s => s with { IncludeSubfolders = value });

    partial void OnFilterTextChanged(string value) => RowsView.Refresh();

    partial void OnResultChanged(RenameResult? value) => RefreshHeader();

    partial void OnSelectedGroupChanged(RenameGroup? oldValue, RenameGroup? newValue)
    {
        if (oldValue is not null)
        {
            oldValue.IsSelected = false;
        }

        if (newValue is not null)
        {
            newValue.IsSelected = true;
        }
    }

    partial void OnSelectedRowChanged(RenameRow? value)
    {
        if (value is not null)
        {
            SelectedGroup = value.Group;
        }
    }

    // Adding files

    [RelayCommand]
    private async Task ChooseFolderAsync()
    {
        if (!IsManualList)
        {
            return;
        }

        var dialog = new OpenFolderDialog
        {
            Title = "Choose folders with episodes, movies or music",
            Multiselect = true,
        };

        if (dialog.ShowDialog() == true)
        {
            await AddPathsAsync(dialog.FolderNames);
        }
    }

    [RelayCommand]
    private async Task ChooseFilesAsync()
    {
        if (!IsManualList)
        {
            return;
        }

        static string Patterns(IEnumerable<string> extensions) => string.Join(";", extensions.Select(e => "*" + e));
        var dialog = new OpenFileDialog
        {
            Title = "Choose video or music files",
            Multiselect = true,
            Filter = $"Video and music files|{Patterns(MediaExtensions())}|Video files|{Patterns(VideoExtensions())}|Music files|{Patterns(MusicExtensions())}|All files|*.*",
        };

        if (dialog.ShowDialog() == true)
        {
            await AddPathsAsync(dialog.FileNames);
        }
    }

    [RelayCommand]
    private void ClearList()
    {
        _batch.Cancel();
        _batch = new CancellationTokenSource();
        _matcher.ClearCache();
        _groupsByKey.Clear();
        SelectedRow = null;
        SelectedGroup = null;
        FilterText = string.Empty;
        Groups.Clear();
        Rows.Clear();
    }

    /// <summary>The video types from Settings, read each time so a change applies straight away.</summary>
    private IReadOnlySet<string> VideoExtensions() => ExtensionList.Parse(_settings.Current.Files.VideoExtensions);

    /// <summary>The music types from Settings.</summary>
    private IReadOnlySet<string> MusicExtensions() => ExtensionList.Parse(_settings.Current.Files.MusicExtensions);

    /// <summary>Video and music types: what adding a folder picks up.</summary>
    private HashSet<string> MediaExtensions() => [.. VideoExtensions().Concat(MusicExtensions())];

    /// <summary>
    /// Adds the files the watch folder found, as if dropped, and with "Rename and move automatically" renames and moves
    /// the ones that come out Ready. Returns null while a rename runs (here or on the other page), so the watcher offers
    /// them again later.
    /// </summary>
    public async Task<WatchRun?> AddFoundAsync(IReadOnlyList<string> files)
    {
        if (Blocked)
        {
            return null;
        }

        var added = await AddPathsAsync(files, fromWatch: true);
        var run = added.Count > 0 && _settings.Current.Watch.AutoRename
            ? await RenameFoundAsync(added)
            : WatchRun.Found(added.Count);
        run = run with
        {
            Kind = added.All(r => r.Item.IsMusic) ? FoundKind.Music : added.Any(r => r.Item.IsMusic) ? FoundKind.Mixed : FoundKind.Videos,
        };
        if (added.Count > 0 && !IsShown)
        {
            HasUnseen = true;
        }

        return run;
    }

    /// <summary>Adds dropped or picked files and folders, groups them and starts matching the new groups.</summary>
    public async Task AddPathsAsync(IEnumerable<string> paths) => await AddPathsAsync(paths, fromWatch: false);

    /// <param name="fromWatch">From the watch folder: files already listed are skipped quietly, and a result summary on screen stays.</param>
    /// <returns>The rows added, matched and planned.</returns>
    private async Task<IReadOnlyList<RenameRow>> AddPathsAsync(IEnumerable<string> paths, bool fromWatch)
    {
        var list = paths.ToList();
        if (list.Count == 0 || IsRenaming)
        {
            return [];
        }

        IReadOnlyList<string> found;
        IsBusy = true;
        try
        {
            var includeSubfolders = IncludeSubfolders;
            var mediaExtensions = MediaExtensions();
            found = await Task.Run(() => MediaFileCollector.Collect(list, includeSubfolders, mediaExtensions));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ShowError("Couldn't read the folder", ex.Message);
            return [];
        }
        finally
        {
            IsBusy = false;
        }

        // A file is in one list only: one on the other page is skipped here.
        var existing = new HashSet<string>(Rows.Select(r => r.Item.FullPath).Concat(_lists.PathsElsewhere(this)), StringComparer.OrdinalIgnoreCase);
        var sidecarExtensions = ExtensionList.Parse(_settings.Current.Files.SidecarExtensions);
        var videoExtensionsNow = VideoExtensions();
        var musicExtensions = MusicExtensions();
        var items = await Task.Run(() =>
        {
            var fresh = found.Where(existing.Add).ToList();
            var music = fresh.Where(f => musicExtensions.Contains(Path.GetExtension(f)) && !videoExtensionsNow.Contains(Path.GetExtension(f))).ToHashSet();
            var videos = fresh.Where(f => !music.Contains(f)).ToList();
            var sidecars = SidecarFinder.FindAll(videos, sidecarExtensions, videoExtensionsNow);
            return fresh.Select(f => music.Contains(f) ? new FileItem(f, [], _tags.Read(f)) : new FileItem(f, sidecars[f])).ToList();
        });

        // Files dropped on the result summary start the next batch; found ones wait behind it.
        if (!fromWatch)
        {
            Result = null;
        }

        if (items.Count == 0)
        {
            if (fromWatch)
            {
                return [];
            }

            _snackbar.Show(
                "No new video or music files",
                $"Nothing to add: no {_settings.Current.Files.VideoExtensions} {_settings.Current.Files.MusicExtensions} files that aren't already in the list.",
                ControlAppearance.Caution,
                new SymbolIcon(SymbolRegular.Info24),
                TimeSpan.FromSeconds(4));
            return [];
        }

        var added = new List<RenameRow>();
        var newGroups = new List<RenameGroup>();
        var grownGroups = new HashSet<RenameGroup>();
        var folderShows = ShowsByFolder(items);
        foreach (var item in items)
        {
            var (key, kind) = RenameGroup.KeyFor(item);
            var (title, year) = item.Music is { } tags ? (tags.Album ?? string.Empty, tags.Year) : (item.Parsed.Title, item.Parsed.Year);

            // "bb.106.mkv" or "Breaking.Bad.Extras.mkv" next to clearly named episodes belongs to that show.
            if (!item.IsMusic && folderShows.TryGetValue(item.Folder, out var folderShow) && key != folderShow.Key && BelongsTo(item.Parsed, folderShow))
            {
                (key, kind, title, year) = (folderShow.Key, GroupKind.Show, folderShow.Title, folderShow.Year);
            }

            if (!_groupsByKey.TryGetValue(key, out var group))
            {
                group = new RenameGroup(key, kind, title, year) { EastAsianIsAnime = _settings.Current.Anime.EastAsianAnimationIsAnime };
                group.PropertyChanged += OnGroupPropertyChanged;
                _groupsByKey[key] = group;
                Groups.Add(group);
                newGroups.Add(group);
            }
            else if (!newGroups.Contains(group))
            {
                grownGroups.Add(group);
            }

            var row = new RenameRow(item, group);
            row.PropertyChanged += OnRowPropertyChanged;
            row.ShowWaiting(WaitingText(group));
            group.Rows.Add(row);
            Rows.Add(row);
            added.Add(row);
        }

        RefreshHeader();
        SelectedGroup ??= Groups.FirstOrDefault();

        // Groups already matched only need names for their new files.
        await Task.WhenAll(
            newGroups.Select(MatchAndPlanAsync)
                .Concat(grownGroups.Select(g => g.State == GroupState.Matched ? PlanGroupAsync(g) : MatchAndPlanAsync(g))));
        return added;
    }

    /// <summary>
    /// For each folder, the show most of its clearly named episodes (S01E02 and the like) belong to,
    /// counting files already in the list too.
    /// </summary>
    private Dictionary<string, FolderShow> ShowsByFolder(IEnumerable<FileItem> newItems) =>
        Rows.Select(r => r.Item).Concat(newItems)
            .Where(i => !i.IsMusic && i.Parsed.Kind == MediaKind.Episode && i.Parsed.Confidence == ParseConfidence.High && i.Parsed.Title.Length > 0)
            .GroupBy(i => i.Folder, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                folder => folder.Key,
                folder =>
                {
                    var main = folder.GroupBy(i => RenameGroup.KeyFor(i.Parsed).Key).OrderByDescending(g => g.Count()).First();
                    var first = main.First().Parsed;
                    return new FolderShow(main.Key, first.Title, main.Select(i => i.Parsed.Year).FirstOrDefault(y => y is not null));
                },
                StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Whether a file whose name doesn't clearly say its show belongs to the show of its folder: a guessed
    /// episode ("Show 106"), a short form of the title ("bb" for "Breaking Bad"), or extras named after the show.
    /// </summary>
    private static bool BelongsTo(ParsedName parsed, FolderShow show)
    {
        var showKey = show.Key[RenameGroup.ShowKeyPrefix.Length..];
        var fileKey = TitleKey.Of(parsed.Title);
        return parsed.Kind switch
        {
            MediaKind.Episode => parsed.Confidence == ParseConfidence.Guess || TitleKey.IsShortFormOf(fileKey, showKey),
            MediaKind.Unknown => fileKey == showKey || fileKey.StartsWith(showKey + " ", StringComparison.Ordinal),
            _ => false,
        };
    }

    private sealed record FolderShow(string Key, string Title, int? Year);

    // Matching and planning

    private async Task MatchAndPlanAsync(RenameGroup group)
    {
        var cancellationToken = _batch.Token;
        foreach (var row in group.Rows)
        {
            row.ShowWaiting(WaitingText(group));
        }

        group.RefreshSummary();
        try
        {
            await _matcher.AutoMatchAsync(group, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        await PlanGroupAsync(group);
    }

    private async Task PlanGroupAsync(RenameGroup group)
    {
        try
        {
            await _matcher.PlanAsync(group, _batch.Token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        PreferNewerVersions(group);
        QueueConflictUpdate();
    }

    /// <summary>When two copies of one episode are added, untick the older one (v1 when there is a v2 or REPACK).</summary>
    private static string WaitingText(RenameGroup group) => group.IsAlbum ? "Reading the tags…" : "Looking up the show on TMDB…";

    private void PreferNewerVersions(RenameGroup group)
    {
        var fresh = group.Rows.Where(r => !r.VersionChecked && r.Plan?.NewName is not null).ToHashSet();
        foreach (var row in fresh)
        {
            row.VersionChecked = true;
        }

        if (!_settings.Current.Anime.PreferNewerVersions || group.IsAlbum)
        {
            return;
        }

        var copies = group.Rows
            .Where(r => r.IsIncluded && r.Plan?.NewName is not null)
            .GroupBy(r => Path.Combine(r.Item.Folder, r.Plan!.NewName!), StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1);

        foreach (var same in copies)
        {
            var newest = same.Max(r => r.Item.Parsed.Version);
            if (same.Count(r => r.Item.Parsed.Version == newest) != 1)
            {
                continue; // No single newest copy: leave it to the user (shown as a conflict).
            }

            foreach (var older in same.Where(r => r.Item.Parsed.Version < newest && fresh.Contains(r)))
            {
                older.IsIncluded = false;
                older.SetNote("Older copy of this episode: the newer release (v2 or REPACK) is kept.");
            }
        }
    }

    /// <summary>Re-checks conflicts once, after a burst of changes (ticking a whole group changes many rows).</summary>
    private void QueueConflictUpdate()
    {
        if (_conflictUpdateQueued)
        {
            return;
        }

        _conflictUpdateQueued = true;
        Dispatcher.CurrentDispatcher.InvokeAsync(
            async () =>
            {
                _conflictUpdateQueued = false;
                await UpdateConflictsAsync();
            },
            DispatcherPriority.Background);
    }

    private async Task UpdateConflictsAsync()
    {
        var version = ++_conflictVersion;

        // Each file, and each of its sidecars, with the row it belongs to.
        var owners = new List<(RenameRow Row, string? SidecarName)>();
        var items = new List<PlannedRename>();
        foreach (var row in Rows.Where(r => r.IsIncluded && !r.IsSkipped && r.Plan?.NewName is not null))
        {
            foreach (var (rename, sidecarName) in row.PlannedRenames())
            {
                items.Add(rename);
                owners.Add((row, sidecarName));
            }
        }

        // File.Exists can be slow on a network share, so check off the UI thread.
        var conflicts = await Task.Run(() => ConflictFinder.Find(items, File.Exists));
        if (version != _conflictVersion)
        {
            return;
        }

        var conflicted = new HashSet<RenameRow>();
        foreach (var (index, message) in conflicts.OrderBy(c => c.Key))
        {
            var (row, sidecarName) = owners[index];
            if (conflicted.Add(row))
            {
                row.SetConflict(sidecarName is null ? message : $"Its file {sidecarName}: {message}");
            }
        }

        foreach (var row in Rows.Where(r => !conflicted.Contains(r)))
        {
            row.SetConflict(null);
        }

        foreach (var group in Groups)
        {
            group.RefreshSummary();
        }

        RefreshCounts();
    }

    private void OnRowPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(RenameRow.IsIncluded))
        {
            QueueConflictUpdate();
        }
    }

    private void OnGroupPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is RenameGroup group && e.PropertyName == nameof(RenameGroup.Numbering) && group.State == GroupState.Matched)
        {
            _ = PlanGroupAsync(group);
        }
    }

    private void OnSettingsChanged(object? sender, AppSettings settings)
    {
        if (settings.Naming == _naming)
        {
            return;
        }

        // New templates: rename preview follows straight away.
        _naming = settings.Naming;
        foreach (var group in Groups.Where(g => g.State == GroupState.Matched))
        {
            _ = PlanGroupAsync(group);
        }
    }

    private void RefreshHeader()
    {
        var shows = Groups.Count(g => g.MatchedKind == GroupKind.Show);
        var movies = Groups.Count(g => g.MatchedKind == GroupKind.Movie);
        var other = Groups.Count(g => g.MatchedKind == GroupKind.Unknown);
        var albums = Groups.Count(g => g.MatchedKind == GroupKind.Album);
        var parts = new List<string>();
        if (shows > 0)
        {
            parts.Add(shows == 1 ? "1 show" : $"{shows} shows");
        }

        if (movies > 0)
        {
            parts.Add(movies == 1 ? "1 movie" : $"{movies} movies");
        }

        if (albums > 0)
        {
            parts.Add(albums == 1 ? "1 album" : $"{albums} albums");
        }

        if (other > 0)
        {
            parts.Add(other == 1 ? "1 group not recognized" : $"{other} groups not recognized");
        }

        Summary = Rows.Count == 0
            ? Result is null ? EmptySummary : "Every file in the list was renamed."
            : $"{(Rows.Count == 1 ? "1 file" : $"{Rows.Count} files")} · {string.Join(", ", parts)}";
    }

    /// <summary>"Untick all" when every file is ticked, otherwise "Tick all".</summary>
    [ObservableProperty]
    private bool _allIncluded = true;

    /// <summary>Ticks or unticks every file in the list, so a few can be picked from a big folder.</summary>
    [RelayCommand]
    private void ToggleAllIncluded()
    {
        var include = !AllIncluded;
        foreach (var row in Rows)
        {
            row.IsIncluded = include;
        }

        foreach (var group in Groups)
        {
            group.RefreshSummary();
        }

        RefreshCounts();
    }

    private void RefreshCounts()
    {
        RefreshHeader();
        AllIncluded = Rows.All(r => r.IsIncluded);
        ReadyCount = Rows.Count(r => r.IsIncluded && r.Status == RenameStatus.Ready);
        CheckCount = Rows.Count(r => r.IsIncluded && r.Status == RenameStatus.Check);
        ConflictCount = Rows.Count(r => r.IsIncluded && r.Status == RenameStatus.Conflict);
        NoMatchCount = Rows.Count(r => r.IsIncluded && r.Status == RenameStatus.NoMatch);
        var renamable = Rows.Count(r => r.CanRename);
        var toMove = Rows.Count(NeedsMoveOnly);
        RenameButtonText = renamable == 0 && toMove > 0
            ? toMove == 1 ? "Move 1 file into library…" : $"Move {toMove} files into library…"
            : renamable == 1 ? "Rename 1 file" : $"Rename {renamable} files";
        RenameCommand.NotifyCanExecuteChanged();
    }

    private bool MatchesFilter(object item)
    {
        if (FilterText.Length == 0 || item is not RenameRow row)
        {
            return true;
        }

        return Contains(row.Item.Name) || Contains(row.NewName) || Contains(row.Group.Title);

        bool Contains(string? text) => text?.Contains(FilterText, StringComparison.OrdinalIgnoreCase) == true;
    }

    // Group actions

    [RelayCommand]
    private async Task FindShowAsync(RenameGroup? group)
    {
        group ??= SelectedGroup;
        if (group is null || group.IsAlbum)
        {
            return; // An album is named from its tags.
        }

        var result = await _dialogs.FindShowAsync(group);
        if (result is null)
        {
            return;
        }

        var cancellationToken = _batch.Token;
        foreach (var row in group.Rows)
        {
            // Episodes picked by hand belong to the old show.
            row.Manual = null;
            row.IsSkipped = false;
            row.ShowWaiting("Loading the episode list…");
        }

        group.RefreshSummary();
        try
        {
            if (result.Choice.Listing is { } listing)
            {
                await _matcher.UseListingAsync(group, result.Choice.Source, listing, result.Choice.Kind, cancellationToken);
            }
            else if (result.Choice.Kind == Core.Matching.MatchKind.Show)
            {
                await _matcher.UseShowAsync(group, result.Choice.Id, MatchHow.Chosen, cancellationToken);
            }
            else
            {
                _matcher.UseMovie(group, result.Choice.ToMovie(), MatchHow.Chosen);
            }

            if (result.Remember)
            {
                _matcher.Remember(group);
            }
        }
        catch (MetadataException ex)
        {
            // The earlier match is gone too: the panel never shows a show the files no longer belong to.
            RenameMatcher.Fail(group, ex.Message);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        SelectedGroup = group;
        await PlanGroupAsync(group);
    }

    [RelayCommand]
    private async Task FindAlbumAsync(RenameGroup? group)
    {
        group ??= SelectedGroup;
        if (group is not { IsAlbum: true } || await _dialogs.FindAlbumAsync(group) is not { } listing)
        {
            return;
        }

        var cancellationToken = _batch.Token;
        foreach (var row in group.Rows)
        {
            row.ShowWaiting("Loading the album's tracks…");
        }

        group.RefreshSummary();
        try
        {
            await _matcher.UseAlbumAsync(group, listing, cancellationToken);
        }
        catch (MetadataException ex)
        {
            group.Album = null;
            group.Release = null;
            group.SongTrack = null;
            RenameMatcher.Fail(group, ex.Message);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        SelectedGroup = group;
        await PlanGroupAsync(group);
    }

    [RelayCommand]
    private Task RetryAsync(RenameGroup? group) => group is null ? Task.CompletedTask : MatchAndPlanAsync(group);

    [RelayCommand]
    private void ToggleGroup(RenameGroup? group)
    {
        if (group is not null)
        {
            group.IsExpanded = !group.IsExpanded;
        }
    }

    [RelayCommand]
    private void ToggleAllGroups()
    {
        AllExpanded = !AllExpanded;
        foreach (var group in Groups)
        {
            group.IsExpanded = AllExpanded;
        }
    }

    // Row actions (right-click menu and keyboard)

    [RelayCommand]
    private async Task EditEpisodeAsync(RenameRow? row)
    {
        row ??= SelectedRow;
        if (row is null || row.Item.IsMusic)
        {
            return;
        }

        var group = row.Group;
        if (group.Show is not { } show)
        {
            if (group.Movie is not null)
            {
                _snackbar.Show("Movies have no episodes", "Use Change match to pick another movie.", ControlAppearance.Info, new SymbolIcon(SymbolRegular.Info24), TimeSpan.FromSeconds(4));
            }
            else
            {
                await FindShowAsync(group);
            }

            return;
        }

        var result = await _dialogs.EditEpisodeAsync(row, show, (season, ct) => _matcher.GetSeasonAsync(show, season, ct), _settings.Current.Naming);
        if (result is null)
        {
            return;
        }

        row.IsSkipped = result.Skip;
        row.Manual = result.Episode;
        row.IsIncluded = !result.Skip;
        await PlanGroupAsync(group);
    }

    [RelayCommand]
    private void ToggleInclude(RenameRow? row)
    {
        row ??= SelectedRow;
        if (row is not null)
        {
            row.IsIncluded = !row.IsIncluded;
        }
    }

    [RelayCommand]
    private void OpenContainingFolder(RenameRow? row)
    {
        row ??= SelectedRow;
        if (row is not null)
        {
            Start("explorer.exe", $"/select,\"{row.Item.FullPath}\"");
        }
    }

    [RelayCommand]
    private void PlayFile(RenameRow? row)
    {
        row ??= SelectedRow;
        if (row is not null)
        {
            Start(row.Item.FullPath, null);
        }
    }

    [RelayCommand]
    private void CopyNewName(RenameRow? row)
    {
        row ??= SelectedRow;
        if (row?.NewName is { } name)
        {
            Clipboard.SetText(name);
        }
    }

    // Renaming and the result summary

    [RelayCommand(CanExecute = nameof(CanRename))]
    private async Task RenameAsync()
    {
        // A file may have appeared in a folder since the last check: look again right before renaming.
        await UpdateConflictsAsync();
        // Files that already have their name go along unchanged, so they can be moved into the library with the others.
        var jobRows = Rows.Where(r => r.CanRename || NeedsMoveOnly(r)).ToList();
        var moveOnly = jobRows.All(r => !r.CanRename);
        var jobs = jobRows.Select(r => r.ToJob()).ToList();
        if (jobs.Count == 0)
        {
            ShowError("Nothing to rename", "No file is ready: check the rows marked Conflict or No match.");
            return;
        }

        if (await RunEngineAsync(() => _engine.Start(jobs), "Renaming…", "Nothing was renamed") is { } journal)
        {
            var result = new RenameResult(journal, jobRows);
            Result = result;
            RemoveRenamedRows(journal);
            if (!result.HasFailures)
            {
                await AfterRenameAsync(result, moveOnly);
            }
        }
    }

    private bool CanRename() => !Blocked && Rows.Any(r => r.CanRename || NeedsMoveOnly(r));

    /// <summary>
    /// Settings → Watch folder → Rename and move automatically: renames the found files that came out Ready (not Check,
    /// Conflict or No match), then moves them into the library unless "After renaming" says never move. It never asks:
    /// when a library folder isn't set or can't be reached the files stay renamed in place, with the Move button.
    /// </summary>
    private async Task<WatchRun> RenameFoundAsync(IReadOnlyList<RenameRow> added)
    {
        await UpdateConflictsAsync();
        var library = _settings.Current.Library;
        var move = library.AfterRename != AfterRenameAction.NeverMove;
        var jobRows = added
            .Where(r => Rows.Contains(r) && r.Status == RenameStatus.Ready && (r.CanRename || (move && NeedsMoveOnly(r))))
            .ToList();
        int Waiting() => added.Count(Rows.Contains);

        // The other page may have started renaming while these were matched: they wait for you then.
        if (jobRows.Count == 0 || Blocked
            || await RunEngineAsync(() => _engine.Start([.. jobRows.Select(r => r.ToJob())]), "Renaming…", "Nothing was renamed") is not { } journal)
        {
            return new WatchRun(added.Count, 0, false, Waiting()) { AutoRenameOn = true };
        }

        var result = new RenameResult(journal, jobRows);
        Result = result;
        RemoveRenamedRows(journal);
        var renamed = journal.Entries.Count(e => !e.IsSidecar && e.State == EntryState.Done);
        var moveJournal = move && !result.HasFailures ? (await MoveWithoutAskingAsync(result, renamed: journal)).Journal : null;
        return new WatchRun(added.Count, renamed, moveJournal is not null, Waiting())
        {
            UndoBatchId = renamed > 0 ? (moveJournal ?? journal).Id : null,
        };
    }

    /// <summary>
    /// "Undo" on the notification of a batch the watch folder renamed and moved: undone here when its result is still
    /// on the page (the move and the rename before it); otherwise History opens on the batch, where Undo is.
    /// </summary>
    public async Task UndoFromNotificationAsync(string batchId)
    {
        if (Result?.Journal.Id == batchId && UndoCommand.CanExecute(null))
        {
            await UndoCommand.ExecuteAsync(null);
            return;
        }

        _history.Select(batchId);
        _navigation.Navigate(typeof(HistoryPage));
    }

    /// <summary>
    /// A file that already has its name but isn't where it goes in the library yet (in another folder, or in the library
    /// under an old show folder): the batch takes it along unchanged, so it can be moved. With no library folder set for
    /// its kind it counts as not there; the Move dialog asks for one.
    /// </summary>
    private bool NeedsMoveOnly(RenameRow row)
    {
        if (!row.IsAlreadyNamed || LibraryItems.ItemFor(row, row.Item.FullPath, [], absolute: false, _naming) is not { } item)
        {
            return false;
        }

        var target = LibraryItems.TargetFolder(item, LibraryItems.RootsFrom(_settings.Current.Library));
        return target is null
            || !string.Equals(Path.GetDirectoryName(row.Item.FullPath), target.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
    }

    [RelayCommand(CanExecute = nameof(CanRetryFailed))]
    private async Task RetryFailedAsync()
    {
        if (Result is not { } result)
        {
            return;
        }

        var journal = result.Journal;
        var (busy, failure) = result.IsMove ? ("Moving into the library…", "Nothing was moved") : ("Renaming…", "Nothing was renamed");
        if (await RunEngineAsync(() => { _engine.Run(journal); return journal; }, busy, failure) is not null)
        {
            result.Refresh();
            if (result.Journal.Action == JournalAction.Rename)
            {
                RemoveRenamedRows(result.Journal);
            }
        }

        RetryFailedCommand.NotifyCanExecuteChanged();
        MoveToLibraryCommand.NotifyCanExecuteChanged();
    }

    private bool CanRetryFailed() => !Blocked && Result?.HasFailures == true;

    /// <summary>"Try again" on the source folders a move couldn't delete.</summary>
    [RelayCommand(CanExecute = nameof(CanRetryFolderCleanup))]
    private async Task RetryFolderCleanupAsync()
    {
        if (Result is not { } result)
        {
            return;
        }

        BusyText = "Deleting the source folders…";
        IsRenaming = true;
        try
        {
            await _cleanup.RetryAsync(result.Journal);
        }
        finally
        {
            IsRenaming = false;
        }

        result.Refresh();
        RetryFolderCleanupCommand.NotifyCanExecuteChanged();
    }

    private bool CanRetryFolderCleanup() => !Blocked && Result?.HasFolderProblems == true;

    /// <summary>Closes the result summary and shows the files that are left (not renamed, excluded, failed).</summary>
    [RelayCommand]
    private void BackToList() => Result = null;

    /// <summary>Closes the result summary and empties the list.</summary>
    [RelayCommand]
    private void StartNewBatch()
    {
        Result = null;
        ClearList();
    }

    // Undo and History

    /// <summary>"Undo this rename" (Ctrl+Z): puts the files of the batch shown in the result summary back.</summary>
    [RelayCommand(CanExecute = nameof(CanUndo))]
    private async Task UndoAsync()
    {
        if (Result is not { } result || await UndoBatchAsync(result.Journal) is not { } undo)
        {
            return;
        }

        // After a move made without asking, the rename before it goes back too (when the move came back whole).
        if (result.Renamed is { } renamed && undo.Entries.All(e => e.State != EntryState.Failed) && await UndoBatchAsync(renamed) is { } undoRename)
        {
            undo = undoRename;
        }

        Result = new RenameResult(undo);
    }

    /// <returns>The undo batch; null when the batch can't be undone (an error was shown).</returns>
    private async Task<RenameJournal?> UndoBatchAsync(RenameJournal journal)
    {
        string? whyNot;
        try
        {
            whyNot = await Task.Run(() => UndoRules.WhyNot(journal, _store.LoadAll()));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            whyNot = ex.Message;
        }

        if (whyNot is not null)
        {
            ShowError("Can't undo", whyNot);
            return null;
        }

        if (await RunEngineAsync(() => _engine.Undo(journal), "Putting the files back…", "Nothing was put back") is not { } undo)
        {
            return null;
        }

        await _cleanup.RemoveCreatedFoldersAsync(journal, undo);
        return undo;
    }

    private bool CanUndo() => !Blocked && Result is { IsUndo: false, Journal.UndoneBy: null };

    [RelayCommand(CanExecute = nameof(CanViewInHistory))]
    private void ViewInHistory()
    {
        if (Result is { } result)
        {
            _history.Select(result.Journal.Id);
            _navigation.Navigate(typeof(HistoryPage));
        }
    }

    private bool CanViewInHistory() => Result is not null;

    // Moving into the library

    /// <summary>"Move N files into library…": opens the Move dialog for the files of the result summary.</summary>
    [RelayCommand(CanExecute = nameof(CanMoveToLibrary))]
    private async Task MoveToLibraryAsync()
    {
        if (Result is not { CanMove: true } result)
        {
            return;
        }

        var items = LibraryItems.From(result.Journal, result.JobRows, _naming);
        if (items.Count == 0)
        {
            _snackbar.Show(
                "Nothing to move",
                "The renamed files are no longer where they were renamed.",
                ControlAppearance.Info,
                new SymbolIcon(SymbolRegular.Info24),
                TimeSpan.FromSeconds(5));
            return;
        }

        var library = _settings.Current.Library;
        var choice = await _dialogs.MoveToLibraryAsync(items, library, _settings.Current.Watch.Folders);
        SaveMoveChoice(choice);
        if (choice.Move)
        {
            var tagged = choice.TagFolders.Count > 0 && await TagFoldersAsync(choice.TagFolders);
            await MoveAsync(items, choice.Roots, choice.Options, choice.DeleteEmptySourceFolders, tagged: tagged);
        }
    }

    /// <summary>
    /// "Add the id tag to the folder name": renames the show or movie folders, as one batch in History (Undo gives them
    /// their old names back). The move after it finds them by their tag.
    /// </summary>
    /// <returns>True when every folder got its tag.</returns>
    private async Task<bool> TagFoldersAsync(IReadOnlyList<PlannedRename> folders)
    {
        var jobs = folders.Select(f => new RenameJob(f)).ToList();
        if (await RunEngineAsync(() => _engine.Start(jobs, JournalAction.TagFolder), "Adding the id to the folder name…", "No folder was renamed") is not { } journal)
        {
            return false;
        }

        if (journal.Entries.FirstOrDefault(e => e.State != EntryState.Done) is { } failed)
        {
            ShowError("The folder kept its name", $"{Path.GetFileName(failed.SourcePath)}: {failed.Error} The files go into it as it is.");
            return false;
        }

        return true;
    }

    private bool CanMoveToLibrary() => !Blocked && Result?.CanMove == true;

    /// <summary>After a rename where every file succeeded: ask, move straight away, or do nothing, as Settings say.</summary>
    /// <param name="moveOnly">Every file already had its name ("Move N files into library…"): the Move dialog opens even when Settings say never move.</param>
    private async Task AfterRenameAsync(RenameResult result, bool moveOnly)
    {
        var library = _settings.Current.Library;
        if (library.AfterRename == AfterRenameAction.NeverMove && !moveOnly)
        {
            return;
        }

        // Move without asking when every folder the batch needs is set and can be reached; otherwise ask.
        if (library.AfterRename == AfterRenameAction.AlwaysMove && (await MoveWithoutAskingAsync(result)).Tried)
        {
            return;
        }

        await MoveToLibraryAsync();
    }

    /// <summary>
    /// Moves the files of a rename into the library with the folders and options from Settings, when every folder the
    /// batch needs is set and can be reached.
    /// </summary>
    /// <param name="renamed">The rename batch, when Undo on the move's result should put that back too.</param>
    /// <returns>
    /// Tried: the folders were there and the move ran (it may still have found nothing to move). Journal: the move batch;
    /// null when nothing was moved.
    /// </returns>
    private async Task<(bool Tried, RenameJournal? Journal)> MoveWithoutAskingAsync(RenameResult result, RenameJournal? renamed = null)
    {
        var library = _settings.Current.Library;
        var items = LibraryItems.From(result.Journal, result.JobRows, _naming);
        var roots = LibraryItems.RootsFrom(library);
        var needed = items.Select(i => i.Kind).Distinct().ToDictionary(k => k, k => roots[k] ?? string.Empty);
        if (items.Count == 0 || !await Task.Run(() => needed.Values.All(r => r.Length > 0 && Directory.Exists(r))))
        {
            return (false, null);
        }

        var options = new LibraryMoveOptions(library.MoveSidecars, library.IfFileExists);
        return (true, await MoveAsync(items, needed, options, library.DeleteEmptySourceFolders, renamed));
    }

    /// <summary>Plans the move against the library as it is now, then moves the files and shows the result.</summary>
    /// <param name="renamed">The rename batch these files come from, when Undo should put that back too.</param>
    /// <returns>The move batch; null when nothing was moved.</returns>
    private async Task<RenameJournal?> MoveAsync(
        IReadOnlyList<LibraryItem> items,
        IReadOnlyDictionary<LibraryKind, string> roots,
        LibraryMoveOptions options,
        bool deleteEmptySourceFolders,
        RenameJournal? renamed = null,
        bool tagged = false)
    {
        LibraryMovePlan plan;
        BusyText = "Moving into the library…";
        IsRenaming = true;
        try
        {
            plan = await Task.Run(() => LibraryMovePlanner.Plan(items, roots, options, new LibraryDisk()));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            ShowError("Nothing was moved", $"The library couldn't be read. {ex.Message}");
            return null;
        }
        finally
        {
            IsRenaming = false;
        }

        if (plan.Jobs.Count == 0 && tagged)
        {
            _snackbar.Show(
                "Id added to the folder name",
                "The files were already there. Jellyfin sees the renamed folder at its next library scan; Undo is in History.",
                ControlAppearance.Success,
                new SymbolIcon(SymbolRegular.CheckmarkCircle24),
                TimeSpan.FromSeconds(6));
            return null;
        }

        if (plan.Jobs.Count == 0)
        {
            _snackbar.Show(
                "Nothing was moved",
                items.Count == 1 ? "The file is already in the library." : "Every file is already in the library.",
                ControlAppearance.Info,
                new SymbolIcon(SymbolRegular.Info24),
                TimeSpan.FromSeconds(5));
            return null;
        }

        if (await RunEngineAsync(() => _engine.Start(plan.Jobs, JournalAction.Move), "Moving into the library…", "Nothing was moved") is not { } journal)
        {
            return null;
        }

        // Never for files from the watch folder (also when moved without asking): their folder is where downloads arrive.
        if (deleteEmptySourceFolders && !KeptSources.AnyInWatchFolder(items, _settings.Current.Watch.Folders))
        {
            await _cleanup.RunAsync(journal, roots.Values);
        }

        Result = new RenameResult(journal, leftInPlace: plan.Skipped) { Renamed = renamed };
        return journal;
    }

    /// <summary>
    /// Folders typed in the dialog are kept when Settings had none. "Remember my answer" also saves the choice, so the
    /// dialog isn't asked again, and on Move every folder and option.
    /// </summary>
    private void SaveMoveChoice(MoveDialogResult choice)
    {
        string? Folder(LibraryKind kind, string? current) =>
            choice.Roots.TryGetValue(kind, out var typed) && typed.Length > 0 && (current is null || (choice.Move && choice.Remember))
                ? typed
                : current;

        _settings.Update(s =>
        {
            var library = s.Library;
            if (choice.Move)
            {
                var tv = Folder(LibraryKind.Tv, library.TvFolder);
                var anime = Folder(LibraryKind.Anime, library.AnimeFolder);
                library = library with
                {
                    TvFolder = tv,
                    // Anime shown with the TV folder (no anime folder set) stays "anime goes into the TV library".
                    AnimeFolder = library.AnimeFolder is null && string.Equals(anime, tv, StringComparison.OrdinalIgnoreCase) ? null : anime,
                    MovieFolder = Folder(LibraryKind.Movies, library.MovieFolder),
                    MusicFolder = Folder(LibraryKind.Music, library.MusicFolder),
                };
            }

            if (choice.Remember)
            {
                library = library with { AfterRename = choice.Move ? AfterRenameAction.AlwaysMove : AfterRenameAction.NeverMove };
                if (choice.Move)
                {
                    library = library with
                    {
                        MoveSidecars = choice.Options.MoveSidecars,
                        IfFileExists = choice.Options.IfFileExists,
                        DeleteEmptySourceFolders = choice.DeleteLocked ? library.DeleteEmptySourceFolders : choice.DeleteEmptySourceFolders,
                    };
                }
            }

            return library == s.Library ? s : s with { Library = library };
        });
    }

    /// <summary>
    /// Puts right a rename that was interrupted last time (the app closed in the middle) and tidies old history.
    /// Called once at startup.
    /// </summary>
    public async Task RecoverInterruptedAsync()
    {
        int putBack;
        try
        {
            putBack = await Task.Run(_engine.RecoverInterrupted);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return; // The history folder can't be read; the next start tries again.
        }

        if (putBack > 0)
        {
            _snackbar.Show(
                "The last rename was interrupted",
                $"The app closed before it finished. {(putBack == 1 ? "1 file was" : $"{putBack} files were")} put back as {(putBack == 1 ? "it" : "they")} were.",
                ControlAppearance.Caution,
                new SymbolIcon(SymbolRegular.Warning24),
                TimeSpan.FromSeconds(8));
        }
    }

    /// <summary>Runs the engine off the UI thread with the workspace locked.</summary>
    /// <returns>The journal, or null when it couldn't be saved (then no file was touched).</returns>
    /// <param name="busyText">Shown under the progress ring.</param>
    /// <param name="failureTitle">Title of the error when the history can't be saved: "Nothing was renamed".</param>
    private async Task<RenameJournal?> RunEngineAsync(Func<RenameJournal> run, string busyText, string failureTitle)
    {
        BusyText = busyText;
        IsRenaming = true;
        try
        {
            var journal = await Task.Run(run);
            LogFailures(journal);
            _notifier.BatchFinished(journal);
            return journal;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ShowError(failureTitle, $"The history couldn't be saved, so no file was touched. {ex.Message}");
            return null;
        }
        finally
        {
            IsRenaming = false;
        }
    }

    /// <summary>Takes the files that now have their new names out of the list; failed files stay.</summary>
    private void RemoveRenamedRows(RenameJournal journal)
    {
        var renamed = journal.Entries
            .Where(e => !e.IsSidecar && e.State == EntryState.Done)
            .Select(e => e.SourcePath)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var row in Rows.Where(r => renamed.Contains(r.Item.FullPath)).ToList())
        {
            row.PropertyChanged -= OnRowPropertyChanged;
            Rows.Remove(row);
            row.Group.Rows.Remove(row);
            if (SelectedRow == row)
            {
                SelectedRow = null;
            }
        }

        foreach (var group in Groups.Where(g => g.Rows.Count == 0).ToList())
        {
            group.PropertyChanged -= OnGroupPropertyChanged;
            _groupsByKey.Remove(group.Key);
            Groups.Remove(group);
            if (SelectedGroup == group)
            {
                SelectedGroup = Groups.FirstOrDefault();
            }
        }

        foreach (var group in Groups)
        {
            group.RefreshSummary();
        }

        RefreshCounts();
        QueueConflictUpdate();
    }

    /// <summary>Opens the match's page on TMDB, TVmaze or MusicBrainz (the side panel's poster).</summary>
    [RelayCommand]
    private void OpenWebPage(RenameGroup? group)
    {
        if ((group ?? SelectedGroup)?.WebPage is { } page)
        {
            Start(page.Url.AbsoluteUri, null);
        }
    }

    private void Start(string fileName, string? arguments)
    {
        try
        {
            Process.Start(new ProcessStartInfo(fileName) { Arguments = arguments ?? string.Empty, UseShellExecute = true });
        }
        catch (Exception ex) when (ex is Win32Exception or FileNotFoundException or InvalidOperationException)
        {
            ShowError("Couldn't open the file", ex.Message);
        }
    }

    private void ShowError(string title, string message)
    {
        _log.LogError("{Title}: {Message}", title, message);
        _snackbar.Show(title, message, ControlAppearance.Danger, new SymbolIcon(SymbolRegular.ErrorCircle24), TimeSpan.FromSeconds(6));
    }

    /// <summary>Every file of a batch that failed, with why, so it can be read in the log after History has moved on.</summary>
    private void LogFailures(RenameJournal journal)
    {
        foreach (var entry in journal.Entries.Where(e => e.State == EntryState.Failed))
        {
            _log.LogWarning("{Action} {Id}: {Source} -> {Target} failed: {Error}", journal.Action, journal.Id, entry.SourcePath, entry.TargetPath, entry.Error);
        }
    }
}
