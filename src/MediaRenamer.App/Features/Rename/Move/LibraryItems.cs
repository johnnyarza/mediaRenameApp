using System.IO;
using MediaRenamer.Core.Library;
using MediaRenamer.Core.Music;
using MediaRenamer.Core.Naming;
using MediaRenamer.Core.Parsing;
using MediaRenamer.Core.Planning;
using MediaRenamer.Core.Renaming;
using MediaRenamer.Core.Settings;

namespace MediaRenamer.App.Features.Rename.Move;

/// <summary>Turns the files of a rename batch into what the library move needs: kind, show or movie, season.</summary>
public static class LibraryItems
{
    /// <summary>Movies go to the movie library, anime (absolute numbers, or Japanese animation on TMDB) to the anime library, the rest to TV.</summary>
    /// <param name="absolute">Also counts as anime: renamed rows have left their group, so the batch says what it held.</param>
    public static LibraryKind KindOf(RenameGroup group, bool absolute = false) =>
        group.IsAlbum ? LibraryKind.Music
        : group.Movie is not null ? LibraryKind.Movies
        : absolute || group.IsAnime ? LibraryKind.Anime
        : LibraryKind.Tv;

    /// <summary>The library folder of each kind from Settings; anime without its own folder goes into the TV library.</summary>
    public static Dictionary<LibraryKind, string?> RootsFrom(LibrarySettings library) => new()
    {
        [LibraryKind.Tv] = library.TvFolder,
        [LibraryKind.Anime] = library.AnimeFolder ?? library.TvFolder,
        [LibraryKind.Movies] = library.MovieFolder,
        [LibraryKind.Music] = library.MusicFolder,
    };

    /// <summary>The renamed videos of <paramref name="journal"/> (with their sidecars), ready to move.</summary>
    /// <param name="jobRows">The row of each job of the journal, by job number.</param>
    public static IReadOnlyList<LibraryItem> From(RenameJournal journal, IReadOnlyList<RenameRow> jobRows, NamingSettings naming)
    {
        // Renamed rows are taken out of their group, so whether a show has absolute numbers is read from the batch.
        var anime = jobRows.Where(r => r.Item.Parsed.Numbering == EpisodeNumbering.Absolute).Select(r => r.Group).ToHashSet();
        var items = new List<LibraryItem>();
        var artTaken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var video in journal.Entries.Where(e => !e.IsSidecar && e.State == EntryState.Done && e.Job < jobRows.Count))
        {
            var row = jobRows[video.Job];
            var group = row.Group;

            // Sidecars that already had the right name weren't in the batch, but they belong with the video too.
            var failed = journal.Entries
                .Where(e => e.IsSidecar && e.Job == video.Job && e.State != EntryState.Done)
                .Select(e => e.TargetPath)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var sidecars = row.Item.Sidecars
                .Select(s => s.TargetFor(video.TargetPath))
                .Where(p => !failed.Contains(p))
                .ToList();

            // An album's cover.jpg and folder.jpg go along with its first track from that folder (or from above "CD1").
            if (row.Item.IsMusic)
            {
                foreach (var folder in new[] { Path.GetDirectoryName(video.TargetPath), AlbumGrouping.AlbumFolder(video.TargetPath) })
                {
                    if (folder is not null && artTaken.Add(folder))
                    {
                        sidecars.AddRange(AlbumArt.In(folder));
                    }
                }
            }

            if (ItemFor(row, video.TargetPath, sidecars, anime.Contains(group), naming) is { } item)
            {
                items.Add(item);
            }
        }

        return items;
    }

    /// <summary>
    /// Where one file goes in the library: kind, show or movie folder, season folder. Null when its group isn't matched or
    /// the file has no episode.
    /// </summary>
    /// <param name="absolute">The batch held files with absolute numbers for this group (see <see cref="KindOf"/>).</param>
    public static LibraryItem? ItemFor(RenameRow row, string videoPath, IReadOnlyList<string> sidecars, bool absolute, NamingSettings naming)
    {
        var group = row.Group;
        if (group.Album is { } album)
        {
            var (artistFolder, albumFolder) = MusicPlanner.Folders(album, naming);
            return new LibraryItem(videoPath, sidecars, LibraryKind.Music, 0, album.Artist, album.Year, artistFolder, albumFolder)
            {
                AlbumTitle = album.Title,
            };
        }

        if (group.Movie is { } movie)
        {
            var values = new TemplateValues { Title = movie.Title, Year = movie.Year };
            return new LibraryItem(
                videoPath, sidecars, LibraryKind.Movies, movie.Id, movie.Title, movie.Year,
                MediaNamer.Render(naming.MovieTemplate, values, naming));
        }

        if (group.Show is { } show && row.Plan?.Episode is { } episode)
        {
            // Files that keep absolute numbers are named S01E105, so they go into Season 01.
            var keepAbsolute = group.Numbering == ShowNumbering.KeepAbsolute && row.Manual is null
                && row.Item.Parsed.Numbering == EpisodeNumbering.Absolute;
            var season = keepAbsolute ? 1 : episode.Season;
            var values = new TemplateValues { Show = show.Name, Year = show.Year, Season = season };
            return new LibraryItem(
                videoPath, sidecars, KindOf(group, absolute), show.IsOnTmdb ? show.Id : 0, show.Name, show.Year,
                MediaNamer.Render(naming.ShowFolderTemplate, values, naming),
                MediaNamer.Render(naming.SeasonFolderTemplate, values, naming),
                season)
            {
                OtherFolderId = show.OtherFolderId,
            };
        }

        return null;
    }

    /// <summary>The folder a file goes to in the library: the kind's folder, then the show or movie folder and the season folder.</summary>
    /// <returns>Null when that kind has no library folder set.</returns>
    public static string? TargetFolder(LibraryItem item, IReadOnlyDictionary<LibraryKind, string?> roots) =>
        roots.TryGetValue(item.Kind, out var root) && !string.IsNullOrEmpty(root)
            ? item.SeasonFolderName is { } season ? Path.Combine(root, item.FolderName, season) : Path.Combine(root, item.FolderName)
            : null;

    /// <summary>The folders the moved files came from, for "Delete the source folder if it ends up empty".</summary>
    public static IEnumerable<string> SourceFolders(RenameJournal journal) =>
        journal.Entries.Where(e => e.State == EntryState.Done).Select(e => Path.GetDirectoryName(e.SourcePath)).OfType<string>();
}
