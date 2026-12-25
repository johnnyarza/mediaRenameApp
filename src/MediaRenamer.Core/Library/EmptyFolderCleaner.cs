using MediaRenamer.Core.Files;

namespace MediaRenamer.Core.Library;

/// <summary>
/// "Delete the source folder if it ends up empty": after a move, removes the folders the files came from when no file
/// is left anywhere inside them. Never removes a drive root or a protected folder (library folders, Downloads…).
/// </summary>
public static class EmptyFolderCleaner
{
    /// <param name="folders">The folders the moved files were in.</param>
    /// <param name="protectedFolders">Folders that are never removed, even when empty.</param>
    /// <returns>The folders that were removed, and the ones left with why.</returns>
    public static FolderCleanup DeleteEmpty(IEnumerable<string> folders, IEnumerable<string> protectedFolders) =>
        DeleteEmpty(folders, protectedFolders, [], new HashSet<string>(), setAside: null);

    /// <summary>
    /// Also removes folders that hold only leftovers (<see cref="LeftoverFiles"/>: Jellyfin's .nfo and pictures) once
    /// <paramref name="setAside"/> has moved those out. Inside a library folder the parents are checked too, up to the
    /// library folder: the show folder goes when its last season folder went and only "tvshow.nfo" and "poster.jpg" are left.
    /// </summary>
    /// <param name="libraryRoots">Library folders: never removed; their leftovers are set aside in them.</param>
    /// <param name="leftoverExtensions">The extensions of leftover files, from Settings.</param>
    /// <param name="setAside">
    /// Moves leftover files out (into the batch's backup) given a folder that stays and the files; false when one couldn't
    /// be moved (the folder is kept). Null: only folders without any file are removed.
    /// </param>
    /// <param name="mediaExtensions">
    /// More extensions that are never leftovers (the video types from Settings), on top of <see cref="MediaFileTypes.Known"/>:
    /// a folder holding such a file is always kept.
    /// </param>
    /// <returns>
    /// The folders that were removed, and the ones left with why. A protected folder, a drive root or one that is gone is
    /// not listed; a parent checked on the way up is listed only when deleting it failed.
    /// </returns>
    public static FolderCleanup DeleteEmpty(
        IEnumerable<string> folders,
        IEnumerable<string> protectedFolders,
        IEnumerable<string> libraryRoots,
        IReadOnlySet<string> leftoverExtensions,
        Func<string, IReadOnlyList<string>, bool>? setAside,
        IReadOnlySet<string>? mediaExtensions = null)
    {
        bool IsLeftover(string file)
        {
            var extension = Path.GetExtension(file);
            return !MediaFileTypes.Known.Contains(extension) && mediaExtensions?.Contains(extension) != true
                && LeftoverFiles.IsLeftover(file, leftoverExtensions);
        }

        var comparer = StringComparer.OrdinalIgnoreCase;
        var roots = libraryRoots.Where(r => r.Length > 0).Select(Normalize).ToList();
        var keep = new HashSet<string>(protectedFolders.Where(p => p.Length > 0).Select(Normalize).Concat(roots), comparer);

        // The same folders by their id, for a path that names one differently (\\nas\… against \\192.168.1.50\…).
        var keepIds = keep.SelectMany(FolderIdentity.SelfAndParents).ToHashSet();
        var sources = new HashSet<string>(comparer);
        var queued = new HashSet<string>(comparer);
        var queue = new PriorityQueue<string, int>(); // Deepest first, so a parent is checked after its sub-folders.
        void Enqueue(string folder)
        {
            if (queued.Add(folder))
            {
                queue.Enqueue(folder, -folder.Count(c => c == Path.DirectorySeparatorChar));
            }
        }

        foreach (var folder in folders.Select(Normalize))
        {
            sources.Add(folder);
            Enqueue(folder);
        }

        var deleted = new List<string>();
        var left = new List<LeftFolder>();
        while (queue.TryDequeue(out var folder, out _))
        {
            if (keep.Contains(folder) || IsDriveRoot(folder) || keep.Any(p => IsInside(p, folder))
                || (keepIds.Count > 0 && FolderIdentity.IdOf(folder) is { } id && keepIds.Contains(id)))
            {
                continue;
            }

            var (files, unreadable) = FilesIn(folder);
            if (unreadable is { } reason)
            {
                left.Add(new LeftFolder(folder, reason));
                continue;
            }

            if (files is null)
            {
                continue; // Gone already.
            }

            var keeping = setAside is null ? files : files.Where(f => !IsLeftover(f)).ToArray();
            if (keeping.Length > 0)
            {
                if (sources.Contains(folder))
                {
                    left.Add(StillHasFiles(folder, keeping));
                }

                continue;
            }

            var root = roots.FirstOrDefault(r => IsInside(folder, r));
            if (files.Length > 0 && !setAside!(root ?? Path.GetDirectoryName(folder)!, files))
            {
                left.Add(new LeftFolder(folder, LeftFolderReason.LeftoversNotSetAside));
                continue;
            }

            try
            {
                Directory.Delete(folder, recursive: true); // Only empty folders are left inside.
                deleted.Add(folder);
            }
            catch (DirectoryNotFoundException)
            {
                continue; // Removed meanwhile.
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                left.Add(WhyNotDeleted(folder, ex));
                continue;
            }

            if (root is not null && Path.GetDirectoryName(folder) is { } parent && !comparer.Equals(parent, root))
            {
                Enqueue(parent);
            }
        }

        return new FolderCleanup(deleted, left);
    }

    /// <summary>The user's own folders (profile, Desktop, Documents, Downloads, Videos…), never deleted.</summary>
    public static IEnumerable<string> UserFolders()
    {
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string[] folders =
        [
            profile,
            Path.Combine(profile, "Downloads"),
            Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonVideos),
        ];
        return folders.Where(f => f.Length > 0);
    }

    /// <summary>Every file under the folder, hidden ones too; null files when it is gone; a reason when it can't be read.</summary>
    private static (string[]? Files, LeftFolderReason? Unreadable) FilesIn(string folder)
    {
        try
        {
            return Directory.Exists(folder)
                ? (Directory.GetFiles(folder, "*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0 }), null)
                : (null, null);
        }
        catch (DirectoryNotFoundException)
        {
            return (null, null);
        }
        catch (UnauthorizedAccessException)
        {
            return (null, LeftFolderReason.NoPermission);
        }
        catch (IOException)
        {
            return (null, LeftFolderReason.Unreachable);
        }
    }

    private static LeftFolder StillHasFiles(string folder, string[] files) =>
        new(folder, LeftFolderReason.StillHasFiles, files.Length, [.. files.Take(3).Select(f => Path.GetRelativePath(folder, f))]);

    /// <summary>Sorts a failed delete by the Windows error behind it.</summary>
    private static LeftFolder WhyNotDeleted(string folder, Exception ex)
    {
        if (ex is UnauthorizedAccessException)
        {
            // Windows also answers "access denied" for a file another program holds open without sharing delete.
            return new LeftFolder(folder, LeftFolderReason.NoPermission);
        }

        var error = ex.HResult & 0xFFFF;
        return error switch
        {
            ErrorDirNotEmpty => StillHasFiles(folder, FilesIn(folder).Files ?? []), // Something was added meanwhile.
            ErrorBadNetPath or ErrorUnexpectedNetError or ErrorNetNameDeleted or ErrorBadNetName
                or ErrorNetworkUnreachable or ErrorHostUnreachable or ErrorSemTimeout => new LeftFolder(folder, LeftFolderReason.Unreachable),
            _ => new LeftFolder(folder, LeftFolderReason.InUse), // Sharing and lock violations, mostly.
        };
    }

    private const int ErrorBadNetPath = 53;
    private const int ErrorUnexpectedNetError = 59;
    private const int ErrorNetNameDeleted = 64;
    private const int ErrorBadNetName = 67;
    private const int ErrorSemTimeout = 121;
    private const int ErrorDirNotEmpty = 145;
    private const int ErrorNetworkUnreachable = 1231;
    private const int ErrorHostUnreachable = 1232;

    /// <summary>True when <paramref name="path"/> is inside <paramref name="folder"/> (so deleting the folder would delete it).</summary>
    private static bool IsInside(string path, string folder) =>
        path.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    private static bool IsDriveRoot(string folder) =>
        string.Equals(Path.GetPathRoot(folder)?.TrimEnd('\\', '/'), folder, StringComparison.OrdinalIgnoreCase);

    private static string Normalize(string folder) => Path.GetFullPath(folder).TrimEnd('\\', '/');
}
