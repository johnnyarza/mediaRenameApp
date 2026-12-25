using System.IO;
using MediaRenamer.Core.Files;
using MediaRenamer.Core.Library;

namespace MediaRenamer.App.Features.Rename.Move;

/// <summary>
/// When "Delete the source folder" has nothing it may delete, so the Move dialog locks it off: the files come from the
/// watch folder (where the next downloads arrive), or they sit right in a library folder, which is never deleted.
/// Folders are compared however their paths are written (<see cref="FolderIdentity"/>).
/// </summary>
public static class KeptSources
{
    /// <summary>Why the source folders stay: a caption for the dialog; null when the option is free to use.</summary>
    public static string? Why(IEnumerable<LibraryItem> items, IReadOnlyList<string> watchFolders, IEnumerable<string> libraryRoots)
    {
        var folders = FoldersOf(items);
        if (InWatchFolder(folders, watchFolders))
        {
            return "Off for files from the watch folder: it stays where it is, for the next downloads.";
        }

        var roots = libraryRoots.Where(r => r.Trim().Length > 0).ToList();
        return folders.Count > 0 && folders.All(f => roots.Any(r => FolderIdentity.IsSame(f, r)))
            ? "Off: the files are right in a library folder, and a library folder is never deleted."
            : null;
    }

    /// <summary>True when any of the files sits in one of the watch folders, or in a folder below one.</summary>
    public static bool AnyInWatchFolder(IEnumerable<LibraryItem> items, IReadOnlyList<string> watchFolders) =>
        InWatchFolder(FoldersOf(items), watchFolders);

    private static bool InWatchFolder(IReadOnlyList<string> folders, IReadOnlyList<string> watchFolders) =>
        watchFolders.Count > 0 && folders.Any(folder => watchFolders.Any(w => FolderIdentity.IsSameOrInside(folder, w)));

    private static List<string> FoldersOf(IEnumerable<LibraryItem> items) =>
        [.. items.Select(i => Path.GetDirectoryName(i.VideoPath)).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase)];
}
