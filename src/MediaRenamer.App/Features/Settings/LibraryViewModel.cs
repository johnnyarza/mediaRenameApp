using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaRenamer.Core.Files;
using MediaRenamer.Core.Library;
using MediaRenamer.Core.Settings;
using Microsoft.Win32;

namespace MediaRenamer.App.Features.Settings;

/// <summary>
/// The library folders (TV, anime, movies) and what happens after renaming.
/// Shown in Settings and in the first-run setup; changes are saved at once.
/// </summary>
public sealed partial class LibraryViewModel : ObservableObject
{
    private readonly SettingsService _settings;
    private bool _isLoading;

    public LibraryViewModel(SettingsService settings)
    {
        _settings = settings;
        Load(settings.Current.Library);

        // The Move dialog can save folders and choices too ("Remember my answer").
        settings.Changed += (_, s) => Load(s.Library);
    }

    [ObservableProperty]
    private AfterRenameAction _afterRename;

    [ObservableProperty]
    private string? _tvFolder;

    [ObservableProperty]
    private string? _animeFolder;

    [ObservableProperty]
    private string? _movieFolder;

    [ObservableProperty]
    private string? _musicFolder;

    /// <summary>Subtitles and .nfo files move with their video.</summary>
    [ObservableProperty]
    private bool _moveSidecars;

    [ObservableProperty]
    private bool _deleteEmptySourceFolders;

    /// <summary>Extensions of the files that don't keep a source folder from being deleted, as typed.</summary>
    [ObservableProperty]
    private string _leftoverExtensions = string.Empty;

    [ObservableProperty]
    private string? _leftoverExtensionsError;

    [ObservableProperty]
    private ExistingFileChoice _ifFileExists;

    partial void OnAfterRenameChanged(AfterRenameAction value) => Save();

    partial void OnTvFolderChanged(string? value) => Save();

    partial void OnAnimeFolderChanged(string? value) => Save();

    partial void OnMovieFolderChanged(string? value) => Save();

    partial void OnMusicFolderChanged(string? value) => Save();

    partial void OnMoveSidecarsChanged(bool value) => Save();

    partial void OnDeleteEmptySourceFoldersChanged(bool value) => Save();

    partial void OnLeftoverExtensionsChanged(string value)
    {
        LeftoverExtensionsError = ExtensionList.Validate(value, allowEmpty: true);
        Save();
    }

    partial void OnIfFileExistsChanged(ExistingFileChoice value) => Save();

    [RelayCommand]
    private void ResetLeftoverExtensions() => LeftoverExtensions = LeftoverFiles.DefaultExtensions;

    [RelayCommand]
    private void BrowseTv() => TvFolder = PickFolder("Choose the TV shows library folder", TvFolder) ?? TvFolder;

    [RelayCommand]
    private void BrowseAnime() => AnimeFolder = PickFolder("Choose the anime library folder", AnimeFolder) ?? AnimeFolder;

    [RelayCommand]
    private void BrowseMovies() => MovieFolder = PickFolder("Choose the movies library folder", MovieFolder) ?? MovieFolder;

    [RelayCommand]
    private void BrowseMusic() => MusicFolder = PickFolder("Choose the music library folder", MusicFolder) ?? MusicFolder;

    private static string? PickFolder(string title, string? current)
    {
        var dialog = new OpenFolderDialog { Title = title };
        if (!string.IsNullOrWhiteSpace(current) && Directory.Exists(current))
        {
            dialog.InitialDirectory = current;
        }

        return dialog.ShowDialog() == true ? dialog.FolderName : null;
    }

    private void Load(LibrarySettings library)
    {
        _isLoading = true;
        AfterRename = library.AfterRename;
        // A folder being typed keeps its text when it means the same as what is saved (quotes, spaces).
        if (Clean(TvFolder) != library.TvFolder)
        {
            TvFolder = library.TvFolder;
        }

        if (Clean(AnimeFolder) != library.AnimeFolder)
        {
            AnimeFolder = library.AnimeFolder;
        }

        if (Clean(MovieFolder) != library.MovieFolder)
        {
            MovieFolder = library.MovieFolder;
        }

        if (Clean(MusicFolder) != library.MusicFolder)
        {
            MusicFolder = library.MusicFolder;
        }

        MoveSidecars = library.MoveSidecars;
        DeleteEmptySourceFolders = library.DeleteEmptySourceFolders;

        // A list being typed keeps its text when it means the same as what is saved, or isn't valid yet.
        if (ExtensionList.Validate(LeftoverExtensions, allowEmpty: true) is null
            && ExtensionList.Normalize(LeftoverExtensions) != library.LeftoverExtensions)
        {
            LeftoverExtensions = library.LeftoverExtensions;
        }

        IfFileExists = library.IfFileExists;
        _isLoading = false;
    }

    private void Save()
    {
        if (_isLoading)
        {
            return;
        }

        _settings.Update(s => s with
        {
            Library = s.Library with
            {
                AfterRename = AfterRename,
                TvFolder = Clean(TvFolder),
                AnimeFolder = Clean(AnimeFolder),
                MovieFolder = Clean(MovieFolder),
                MusicFolder = Clean(MusicFolder),
                MoveSidecars = MoveSidecars,
                DeleteEmptySourceFolders = DeleteEmptySourceFolders,
                LeftoverExtensions = LeftoverExtensionsError is null
                    ? ExtensionList.Normalize(LeftoverExtensions)
                    : s.Library.LeftoverExtensions,
                IfFileExists = IfFileExists,
            },
        });
    }

    /// <summary>Blank becomes "not set"; quotes pasted from Explorer's "Copy as path" are removed.</summary>
    private static string? Clean(string? folder)
    {
        var trimmed = folder?.Trim().Trim('"').Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }
}
