using MediaRenamer.Core.Metadata;
using MediaRenamer.Core.Naming;
using MediaRenamer.Core.Planning;
using MediaRenamer.Core.Renaming;
using MediaRenamer.Core.Settings;

namespace MediaRenamer.Core.Library;

/// <summary>
/// Works out where renamed files go in the library: "TV root\Show (Year) [tmdbid-…]\Season 01\file". Show, movie and
/// season folders that already exist are used as they are (never renamed); only new folders get the [tmdbid-…] tag.
/// </summary>
public static class LibraryMovePlanner
{
    /// <summary>Files shown per folder in the preview before "… N more".</summary>
    public const int PreviewFilesPerFolder = 4;

    /// <param name="roots">The library folder of each kind. Items whose kind has none are left out.</param>
    public static LibraryMovePlan Plan(
        IReadOnlyList<LibraryItem> items,
        IReadOnlyDictionary<LibraryKind, string> roots,
        LibraryMoveOptions options,
        ILibraryDisk disk)
    {
        var comparer = StringComparer.OrdinalIgnoreCase;
        var taken = new HashSet<string>(comparer);
        var jobs = new List<RenameJob>();
        var alreadyThere = new List<string>();
        var skipped = new List<string>();
        var tree = new Node(string.Empty, isNew: false);
        var untagged = new List<PlannedRename>();

        foreach (var item in items)
        {
            if (!roots.TryGetValue(item.Kind, out var root) || string.IsNullOrWhiteSpace(root))
            {
                continue;
            }

            root = RootFor(item, root.TrimEnd('\\', '/'), roots, disk);
            var (folder, folderChain) = FolderFor(item, root, disk);
            if (UntaggedFolder(item, root, folderChain) is { } toTag && !untagged.Any(u => comparer.Equals(u.SourcePath, toTag.SourcePath)))
            {
                untagged.Add(toTag);
            }

            var target = Path.Combine(folder, Path.GetFileName(item.VideoPath));
            var replace = false;

            if (disk.FileExists(target) || taken.Contains(target))
            {
                alreadyThere.Add(Path.GetFileName(item.VideoPath));
                switch (options.IfFileExists)
                {
                    case ExistingFileChoice.Skip:
                        skipped.Add(item.VideoPath);
                        continue;
                    case ExistingFileChoice.Replace when !taken.Contains(target):
                        replace = true;
                        break;
                    default:
                        target = FreeName(target, disk, taken);
                        break;
                }
            }

            taken.Add(target);
            var oldStem = Path.GetFileNameWithoutExtension(item.VideoPath);
            var newStem = Path.GetFileNameWithoutExtension(target);
            // A music file's "sidecars" are the album's pictures, which always go with it.
            var sidecars = options.MoveSidecars || item.Kind == LibraryKind.Music
                ? item.SidecarPaths.Select(s => new PlannedRename(s, Path.Combine(folder, SidecarName(Path.GetFileName(s), oldStem, newStem)))).ToList()
                : [];

            // An album's cover.jpg goes along once; one already in the album folder is kept.
            sidecars.RemoveAll(s => item.Kind == LibraryKind.Music && (taken.Contains(s.TargetPath) || disk.FileExists(s.TargetPath)));
            foreach (var sidecar in sidecars)
            {
                taken.Add(sidecar.TargetPath);
            }

            jobs.Add(new RenameJob(new PlannedRename(item.VideoPath, target), sidecars, replace));

            var node = tree.Child(root + Path.DirectorySeparatorChar, isNew: false);
            foreach (var (name, isNew) in folderChain)
            {
                node = node.Child(name + Path.DirectorySeparatorChar, isNew);
            }

            var videoName = Path.GetFileName(target);
            node.File(videoName, videoName);
            foreach (var sidecar in sidecars)
            {
                // Listed right after their video.
                node.File(Path.GetFileName(sidecar.TargetPath), videoName + "\u0001" + Path.GetFileName(sidecar.TargetPath));
            }
        }

        var preview = new List<PreviewLine>();
        foreach (var root in tree.Children)
        {
            preview.Add(new PreviewLine(string.Empty, root.Name));
            Render(root, string.Empty, preview);
        }

        return new LibraryMovePlan(jobs, alreadyThere, skipped, preview) { UntaggedFolders = untagged };
    }

    /// <summary>The show or movie folder the item goes into, when it is already there and has no id tag: with its tagged name.</summary>
    private static PlannedRename? UntaggedFolder(LibraryItem item, string root, List<(string Name, bool IsNew)> chain)
    {
        if (item.Kind == LibraryKind.Music || chain.Count == 0 || chain[0].IsNew)
        {
            return null;
        }

        var name = chain[0].Name;
        if (LibraryFolderMatcher.IdTag(name) is not null || LibraryFolderMatcher.OtherIdTag(name) is not null
            || (item.TmdbId == 0 && item.OtherFolderId is null))
        {
            return null;
        }

        var tagged = MediaNamer.WithTag(name.Trim(), item.OtherFolderId ?? FolderId.Tmdb(item.TmdbId));
        return new PlannedRename(Path.Combine(root, name), Path.Combine(root, tagged));
    }

    /// <summary>
    /// True when the folder found for the show is only where the files were downloaded: untagged, the file itself sits in it
    /// (not in a season folder below), and for a show it has no season folders. Such a folder ("Animes\clevatess" holding
    /// the loose episodes) is not the show's library folder, so the files go into a new, tagged one and the old folder can
    /// be cleaned up like any source folder.
    /// </summary>
    private static bool IsDownloadFolder(LibraryItem item, string root, string folderName, ILibraryDisk disk)
    {
        if (LibraryFolderMatcher.IdTag(folderName) is not null || LibraryFolderMatcher.OtherIdTag(folderName) is not null)
        {
            return false;
        }

        var folder = Path.Combine(root, folderName);
        if (!string.Equals(Path.TrimEndingDirectorySeparator(Path.GetDirectoryName(item.VideoPath) ?? ""), folder, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return item.SeasonFolderName is null || !disk.FolderNames(folder).Any(LibraryFolderMatcher.IsSeasonFolder);
    }

    /// <summary>
    /// TV or anime: where the library already has the show. Which one TMDB's data points at (Japanese animation is anime)
    /// can differ from where the user keeps a show, Chinese animation in the anime library for one. So the show's folder in
    /// the other library (tagged, or named like it, not only where it was downloaded) moves it there, and so does a file
    /// that already sits in the other library; otherwise it goes where its kind says.
    /// </summary>
    private static string RootFor(LibraryItem item, string root, IReadOnlyDictionary<LibraryKind, string> roots, ILibraryDisk disk)
    {
        LibraryKind? otherKind = item.Kind switch
        {
            LibraryKind.Tv => LibraryKind.Anime,
            LibraryKind.Anime => LibraryKind.Tv,
            _ => null,
        };
        if (otherKind is not { } kind || !roots.TryGetValue(kind, out var other) || string.IsNullOrWhiteSpace(other))
        {
            return root;
        }

        other = other.TrimEnd('\\', '/');
        if (string.Equals(other, root, StringComparison.OrdinalIgnoreCase) || HasShowFolder(item, root, disk))
        {
            return root;
        }

        return HasShowFolder(item, other, disk) || (IsInside(item.VideoPath, other) && !IsInside(item.VideoPath, root)) ? other : root;
    }

    private static bool HasShowFolder(LibraryItem item, string root, ILibraryDisk disk) =>
        LibraryFolderMatcher.FindShowFolder(disk.FolderNames(root), item.FolderName, item.TmdbId, item.Title, item.Year, item.OtherFolderId) is { } name
        && !IsDownloadFolder(item, root, name, disk);

    private static bool IsInside(string path, string folder) =>
        path.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    /// <returns>The folder the item goes into, and the folders below the root on the way, each marked new or existing.</returns>
    private static (string Folder, List<(string Name, bool IsNew)> Chain) FolderFor(LibraryItem item, string root, ILibraryDisk disk)
    {
        var chain = new List<(string, bool)>();
        if (item.Kind == LibraryKind.Music)
        {
            return MusicFolderFor(item, root, disk, chain);
        }

        var existingShow = LibraryFolderMatcher.FindShowFolder(disk.FolderNames(root), item.FolderName, item.TmdbId, item.Title, item.Year, item.OtherFolderId);
        if (existingShow is not null && IsDownloadFolder(item, root, existingShow, disk))
        {
            existingShow = null;
        }

        var showName = existingShow ?? MediaNamer.WithTag(item.FolderName, item.OtherFolderId ?? FolderId.Tmdb(item.TmdbId));
        var folder = Path.Combine(root, showName);
        chain.Add((showName, existingShow is null));

        if (item.SeasonFolderName is { } seasonFolderName && item.Season is { } season)
        {
            var existingSeason = existingShow is null ? null : LibraryFolderMatcher.FindSeasonFolder(disk.FolderNames(folder), season);
            var seasonName = existingSeason ?? seasonFolderName;
            folder = Path.Combine(folder, seasonName);
            chain.Add((seasonName, existingSeason is null));
        }

        return (folder, chain);
    }

    /// <summary>
    /// "Music\Artist\Album (Year)": an artist or album folder already there is used when its name says the same (case,
    /// punctuation and, for albums, a missing year aside). Nothing gets an id tag.
    /// </summary>
    private static (string Folder, List<(string Name, bool IsNew)> Chain) MusicFolderFor(
        LibraryItem item, string root, ILibraryDisk disk, List<(string Name, bool IsNew)> chain)
    {
        var existingArtist = LibraryFolderMatcher.FindNamedFolder(disk.FolderNames(root), item.FolderName, item.Title, null);
        var artistName = existingArtist ?? item.FolderName;
        var folder = Path.Combine(root, artistName);
        chain.Add((artistName, existingArtist is null));

        if (item.SeasonFolderName is { } albumFolderName)
        {
            var existingAlbum = existingArtist is null
                ? null
                : LibraryFolderMatcher.FindNamedFolder(disk.FolderNames(folder), albumFolderName, item.AlbumTitle ?? albumFolderName, item.Year);
            var albumName = existingAlbum ?? albumFolderName;
            folder = Path.Combine(folder, albumName);
            chain.Add((albumName, existingAlbum is null));
        }

        return (folder, chain);
    }

    /// <summary>"Show - S01E01.mkv" → "Show - S01E01 (2).mkv", or the first number that is free.</summary>
    private static string FreeName(string target, ILibraryDisk disk, HashSet<string> taken)
    {
        var folder = Path.GetDirectoryName(target) ?? string.Empty;
        var stem = Path.GetFileNameWithoutExtension(target);
        var extension = Path.GetExtension(target);
        for (var n = 2; ; n++)
        {
            var candidate = Path.Combine(folder, $"{stem} ({n}){extension}");
            if (!disk.FileExists(candidate) && !taken.Contains(candidate))
            {
                return candidate;
            }
        }
    }

    /// <summary>A sidecar's name follows its video's: "Show - S01E01.en.srt" → "Show - S01E01 (2).en.srt".</summary>
    private static string SidecarName(string name, string oldStem, string newStem) =>
        name.StartsWith(oldStem, StringComparison.OrdinalIgnoreCase) ? newStem + name[oldStem.Length..] : name;

    private static void Render(Node folder, string indent, List<PreviewLine> lines)
    {
        var folders = folder.Children.OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase).ToList();
        var files = folder.Files.OrderBy(f => f.SortKey, StringComparer.OrdinalIgnoreCase).Select(f => f.Name).ToList();
        var shownFiles = files.Count > PreviewFilesPerFolder + 1 ? files.Take(PreviewFilesPerFolder).ToList() : files;
        var more = files.Count - shownFiles.Count;

        var entries = folders.Select(f => (Folder: (Node?)f, File: (string?)null))
            .Concat(shownFiles.Select(f => (Folder: (Node?)null, File: (string?)f)))
            .ToList();
        if (more > 0)
        {
            entries.Add((null, $"… {more} more"));
        }

        for (var i = 0; i < entries.Count; i++)
        {
            var last = i == entries.Count - 1;
            var prefix = indent + (last ? "└─ " : "├─ ");
            if (entries[i].Folder is { } child)
            {
                lines.Add(new PreviewLine(prefix, child.Name, child.IsNew));
                Render(child, indent + (last ? "   " : "│  "), lines);
            }
            else
            {
                lines.Add(new PreviewLine(prefix, entries[i].File!));
            }
        }
    }

    private sealed class Node(string name, bool isNew)
    {
        public string Name { get; } = name;

        public bool IsNew { get; } = isNew;

        public List<Node> Children { get; } = [];

        public List<(string Name, string SortKey)> Files { get; } = [];

        public Node Child(string name, bool isNew)
        {
            var child = Children.FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
            if (child is null)
            {
                child = new Node(name, isNew);
                Children.Add(child);
            }

            return child;
        }

        public void File(string name, string sortKey) => Files.Add((name, sortKey));
    }
}
