using System.Windows.Data;
using MediaRenamer.App.Features.Rename.EditEpisode;
using MediaRenamer.App.Features.Rename.FindAlbum;
using MediaRenamer.App.Features.Rename.FindShow;
using MediaRenamer.App.Features.Rename.Move;
using MediaRenamer.App.Services.Tracker;
using MediaRenamer.Core.Library;
using MediaRenamer.Core.Metadata;
using MediaRenamer.Core.Music;
using MediaRenamer.Core.Settings;
using Wpf.Ui;
using Wpf.Ui.Controls;

namespace MediaRenamer.App.Features.Rename;

/// <summary>Opens the rename screen's dialogs (Find the show, Edit episode, Move into library) and returns what the user chose.</summary>
public sealed class RenameDialogs
{
    private readonly IContentDialogService _dialogs;
    private readonly IMetadataProvider _provider;
    private readonly IReadOnlyList<IOtherSource> _otherSources;
    private readonly HandAddedLookup _handAdded;
    private readonly TrackerHealthMonitor _trackerHealth;
    private readonly TrackerConnectionStore _trackerStore;
    private readonly IAlbumSource _albums;

    public RenameDialogs(
        IContentDialogService dialogs,
        IMetadataProvider provider,
        IEnumerable<IOtherSource> otherSources,
        HandAddedLookup handAdded,
        TrackerHealthMonitor trackerHealth,
        TrackerConnectionStore trackerStore,
        IAlbumSource albums)
    {
        _albums = albums;
        _dialogs = dialogs;
        _provider = provider;
        _otherSources = [.. otherSources];
        _handAdded = handAdded;
        _trackerHealth = trackerHealth;
        _trackerStore = trackerStore;
    }

    /// <returns>The chosen show or movie, or null when the user cancels.</returns>
    public async Task<FindShowResult?> FindShowAsync(RenameGroup group)
    {
        var searchMovies = group.Movie is not null || (group.Show is null && group.Kind == GroupKind.Movie);
        var viewModel = new FindShowViewModel(_provider, _otherSources, group.SearchTitle, group.SearchYear, searchMovies, group.Rows[0].Item.Name);
        var dialog = CreateDialog(group.NeedsMatch ? "Find the show" : "Change match", new FindShowView(viewModel), "Use this");
        dialog.SetBinding(ContentDialog.IsPrimaryButtonEnabledProperty, new Binding(nameof(FindShowViewModel.HasSelection)) { Source = viewModel });

        var result = await _dialogs.ShowAsync(dialog, CancellationToken.None);
        return result == ContentDialogResult.Primary && viewModel.Selected is { } choice
            ? new FindShowResult(choice, viewModel.Remember)
            : null;
    }

    /// <returns>The chosen album, or null when the user cancels.</returns>
    public async Task<AlbumListing?> FindAlbumAsync(RenameGroup group)
    {
        var files = group.Rows.Select(r => (r.Item.FullPath, Tags: r.Item.Music ?? MusicTags.Empty)).ToList();
        // A song on its own is searched by its title; an album by its name.
        var song = group.SongTrack is { } found ? (found.Artist, found.Title) : files.Count == 1 ? AlbumMatcher.SongQueryFor(files[0]) : null;
        var (artist, album) = song is { } s
            ? (s.Artist, string.Empty)
            : group.Album is { } matched ? (matched.Artist, matched.Title) : AlbumMatcher.QueryFor(files) ?? (null, string.Empty);
        var viewModel = new FindAlbumViewModel(
            _albums, artist == AlbumInfo.VariousArtists ? null : artist, album, song?.Title, files.Count, group.Rows[0].Item.Name);
        var dialog = CreateDialog(group.NeedsMatch ? "Find the album" : "Change album", new FindAlbumView(viewModel), "Use this");
        dialog.SetBinding(ContentDialog.IsPrimaryButtonEnabledProperty, new Binding(nameof(FindAlbumViewModel.HasSelection)) { Source = viewModel });

        var result = await _dialogs.ShowAsync(dialog, CancellationToken.None);
        return result == ContentDialogResult.Primary ? viewModel.Selected?.Listing : null;
    }

    /// <returns>The chosen episode (or skip), or null when the user cancels.</returns>
    public async Task<EditEpisodeResult?> EditEpisodeAsync(
        RenameRow row,
        ShowDetails show,
        Func<int, CancellationToken, Task<SeasonDetails>> getSeason,
        NamingSettings naming)
    {
        var viewModel = new EditEpisodeViewModel(show, row, getSeason, naming);
        var dialog = CreateDialog("Edit episode", new EditEpisodeView(viewModel), "Save");
        dialog.SetBinding(ContentDialog.IsPrimaryButtonEnabledProperty, new Binding(nameof(EditEpisodeViewModel.CanSave)) { Source = viewModel });

        var result = await _dialogs.ShowAsync(dialog, CancellationToken.None);
        return result == ContentDialogResult.Primary ? viewModel.GetResult() : null;
    }

    /// <returns>What the user chose; Move is false for "Keep them where they are".</returns>
    /// <param name="watchFolders">Settings → Watch folder, so files from there keep their source folder.</param>
    public async Task<MoveDialogResult> MoveToLibraryAsync(IReadOnlyList<LibraryItem> items, LibrarySettings library, IReadOnlyList<string> watchFolders)
    {
        var tracker = new TrackerLink(_trackerHealth.CheckAsync(), _trackerStore.RemindWhenNotSetUp, () => _trackerStore.RemindWhenNotSetUp = false);
        var viewModel = new MoveToLibraryViewModel(items, library, _handAdded.NotesAsync(items), tracker, watchFolders);
        var dialog = CreateDialog("Move them into your Jellyfin library?", new MoveToLibraryView(viewModel), "Move");
        dialog.CloseButtonText = "Keep them where they are";
        dialog.SetBinding(ContentDialog.PrimaryButtonTextProperty, new Binding(nameof(MoveToLibraryViewModel.MoveButtonText)) { Source = viewModel });
        dialog.SetBinding(ContentDialog.IsPrimaryButtonEnabledProperty, new Binding(nameof(MoveToLibraryViewModel.CanMove)) { Source = viewModel });

        var result = await _dialogs.ShowAsync(dialog, CancellationToken.None);
        return viewModel.GetResult(result == ContentDialogResult.Primary);
    }

    private static ContentDialog CreateDialog(string title, object content, string primaryText) => new()
    {
        Title = title,
        Content = content,
        PrimaryButtonText = primaryText,
        CloseButtonText = "Cancel",
        DefaultButton = ContentDialogButton.Primary,
        DialogMaxWidth = 680,
    };
}
