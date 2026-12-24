using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaRenamer.Core.Library;
using Microsoft.Win32;

namespace MediaRenamer.App.Features.Rename.Move;

/// <summary>One library folder field of the move dialog (TV, anime, movies or music), with Browse.</summary>
public sealed partial class LibraryFolderRow : ObservableObject
{
    private readonly Action _changed;

    public LibraryFolderRow(LibraryKind kind, string? path, Action changed)
    {
        Kind = kind;
        _path = path ?? string.Empty;
        _changed = changed;
    }

    public LibraryKind Kind { get; }

    public string Label => Kind switch
    {
        LibraryKind.Anime => "Anime library folder",
        LibraryKind.Movies => "Movies library folder",
        LibraryKind.Music => "Music library folder",
        _ => "TV library folder",
    };

    [ObservableProperty]
    private string _path;

    /// <summary>The folder as typed, without quotes from Explorer's "Copy as path"; empty when not set.</summary>
    public string CleanPath => Path.Trim().Trim('"').Trim();

    partial void OnPathChanged(string value) => _changed();

    [RelayCommand]
    private void Browse()
    {
        var dialog = new OpenFolderDialog { Title = "Choose the " + Label.ToLowerInvariant() };
        if (CleanPath.Length > 0 && Directory.Exists(CleanPath))
        {
            dialog.InitialDirectory = CleanPath;
        }

        if (dialog.ShowDialog() == true)
        {
            Path = dialog.FolderName;
        }
    }
}
