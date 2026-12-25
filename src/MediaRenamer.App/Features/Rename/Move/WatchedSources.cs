using System.IO;
using MediaRenamer.Core.Files;
using MediaRenamer.Core.Library;

namespace MediaRenamer.App.Features.Rename.Move;

/// <summary>
/// Files moved out of a watch folder: their source folders are never deleted, since the folder they sit in (or one above
/// it) is the watch folder itself, where the next downloads arrive.
/// </summary>
public static class WatchedSources
{
    /// <summary>
    /// True when any of the files sits in one of the watch folders, or in a folder below one, however the path names it:
    /// a file dropped from <c>\\192.168.1.50\…\Torrents</c> is in the watch folder <c>\\nas\…\Torrents</c>.
    /// </summary>
    public static bool AnyIn(IEnumerable<LibraryItem> items, IReadOnlyList<string> watchFolders) =>
        watchFolders.Count > 0 && items
            .Select(i => Path.GetDirectoryName(i.VideoPath))
            .OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Any(folder => watchFolders.Any(w => FolderIdentity.IsSameOrInside(folder, w)));
}
