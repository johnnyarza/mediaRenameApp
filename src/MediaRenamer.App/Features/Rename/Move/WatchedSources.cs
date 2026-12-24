using System.IO;
using MediaRenamer.Core.Library;

namespace MediaRenamer.App.Features.Rename.Move;

/// <summary>
/// Files moved out of a watch folder: their source folders are never deleted, since the folder they sit in (or one above
/// it) is the watch folder itself, where the next downloads arrive.
/// </summary>
public static class WatchedSources
{
    /// <summary>True when any of the files sits in one of the watch folders, or in a folder below one.</summary>
    public static bool AnyIn(IEnumerable<LibraryItem> items, IReadOnlyList<string> watchFolders) =>
        watchFolders.Count > 0 && items.Any(i => watchFolders.Any(w => IsInside(i.VideoPath, w)));

    private static bool IsInside(string path, string folder)
    {
        var root = Path.TrimEndingDirectorySeparator(folder.Trim());
        return root.Length > 0 && path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }
}
