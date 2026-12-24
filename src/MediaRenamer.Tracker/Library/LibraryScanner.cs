using System.Globalization;
using System.Text.RegularExpressions;
using MediaRenamer.Core.Library;
using MediaRenamer.Core.Parsing;
using MediaRenamer.Core.Settings;
using MediaRenamer.Tracker.Data;
using Microsoft.EntityFrameworkCore;

namespace MediaRenamer.Tracker.Library;

/// <summary>
/// Reads the library folders into the database: one row per video file, one per show or movie folder. Incremental:
/// a file whose size and modified time haven't changed is not parsed again.
/// </summary>
public sealed partial class LibraryScanner(TrackerDbContext db, ILogger<LibraryScanner> logger)
{
    private static readonly HashSet<string> VideoExtensions = new(
        new FileSettings().VideoExtensions.Split(' ', StringSplitOptions.RemoveEmptyEntries), StringComparer.OrdinalIgnoreCase);

    /// <summary>Jellyfin's folders for extras, and anime creditless openings and endings: their videos aren't episodes.</summary>
    private static readonly HashSet<string> ExtrasFolders = new(
        ["extras", "featurettes", "behind the scenes", "deleted scenes", "interviews", "scenes", "shorts", "trailers", "clips", "other", "samples",
         "nc", "ncop", "nced", "creditless"],
        StringComparer.OrdinalIgnoreCase);

    public async Task<ScanCounts> ScanAsync(CancellationToken cancellationToken)
    {
        var total = new ScanCounts(0, 0, 0);
        foreach (var root in await db.LibraryRoots.ToListAsync(cancellationToken))
        {
            if (!Directory.Exists(root.Path))
            {
                logger.LogWarning("Library folder {Path} isn't there; skipped (is it mounted?)", root.Path);
                continue;
            }

            var counts = await ScanRootAsync(root, cancellationToken);
            total = new ScanCounts(total.Files + counts.Files, total.Changed + counts.Changed, total.Removed + counts.Removed);
        }

        await db.SaveChangesAsync(cancellationToken);
        return total;
    }

    private async Task<ScanCounts> ScanRootAsync(LibraryRoot root, CancellationToken cancellationToken)
    {
        var isMovies = root.Kind == LibraryKind.Movies;
        var known = await db.MediaFiles.Where(f => f.LibraryRootId == root.Id).ToDictionaryAsync(f => f.RelativePath, StringComparer.Ordinal, cancellationToken);
        var series = await db.Series.Where(s => s.LibraryRootId == root.Id).ToDictionaryAsync(s => s.FolderName!, StringComparer.Ordinal, cancellationToken);
        var movies = await db.Movies.Where(m => m.LibraryRootId == root.Id).ToDictionaryAsync(m => m.FolderName!, StringComparer.Ordinal, cancellationToken);

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var changed = 0;
        foreach (var file in EnumerateVideos(new DirectoryInfo(root.Path)))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var relative = Path.GetRelativePath(root.Path, file.FullName).Replace('\\', '/');
            seen.Add(relative);
            var modified = file.LastWriteTimeUtc;
            // Unchanged files are skipped, except names that couldn't be read: a newer parser may read them now.
            if (known.TryGetValue(relative, out var row) && row.Size == file.Length && row.ModifiedAt == modified
                && !(row.Problem is not null && row.ParsedEpisodes is null && row.MovieId is null))
            {
                continue;
            }

            if (row is null)
            {
                row = new MediaFile { LibraryRoot = root, RelativePath = relative };
                db.MediaFiles.Add(row);
            }

            row.Size = file.Length;
            row.ModifiedAt = modified;
            if (isMovies)
            {
                DescribeMovieFile(row, root, movies);
            }
            else
            {
                DescribeEpisodeFile(row, root, series);
            }

            changed++;
        }

        // An unmounted disk often shows up as an empty folder: don't forget the whole library because of it.
        if (seen.Count == 0 && known.Count > 0)
        {
            logger.LogWarning("Library folder {Path} is empty but had {Count} files; nothing removed (is it mounted?)", root.Path, known.Count);
            return new ScanCounts(0, changed, 0);
        }

        var gone = known.Values.Where(f => !seen.Contains(f.RelativePath)).ToList();
        db.MediaFiles.RemoveRange(gone);

        var folders = seen.Select(TopFolder).OfType<string>().ToHashSet(StringComparer.Ordinal);
        db.Series.RemoveRange(series.Values.Where(s => !folders.Contains(s.FolderName!)));
        db.Movies.RemoveRange(movies.Values.Where(m => !folders.Contains(m.FolderName!)));

        return new ScanCounts(seen.Count, changed, gone.Count);
    }

    private void DescribeEpisodeFile(MediaFile row, LibraryRoot root, Dictionary<string, Series> series)
    {
        row.Series = null;
        row.ParsedSeason = null;
        row.ParsedEpisodes = null;
        row.Problem = null;

        if (TopFolder(row.RelativePath) is not { } folder)
        {
            row.Problem = "Not in a show folder. Jellyfin expects Show (Year)/Season 01/file.";
            return;
        }

        row.Series = GetOrAdd(series, folder, name =>
        {
            var (title, year) = LibraryFolderMatcher.SplitYear(LibraryFolderMatcher.StripTags(name));
            var added = new Series { LibraryRoot = root, Kind = root.Kind, FolderName = name, Title = title, Year = year, TmdbId = LibraryFolderMatcher.IdTag(name) };
            db.Series.Add(added);
            return added;
        });

        var parsed = FileNameParser.Parse(row.RelativePath);
        if (parsed.Episodes.Count == 0)
        {
            row.Problem = "Couldn't read the episode number from the name.";
            return;
        }

        row.ParsedSeason = parsed.Numbering == EpisodeNumbering.Absolute ? null : parsed.Season ?? 1;
        row.ParsedEpisodes = string.Join(',', parsed.Episodes.Select(e => e.ToString(CultureInfo.InvariantCulture)));
    }

    private void DescribeMovieFile(MediaFile row, LibraryRoot root, Dictionary<string, Movie> movies)
    {
        row.Movie = null;
        row.Problem = null;

        if (TopFolder(row.RelativePath) is not { } folder)
        {
            row.Problem = "Not in a movie folder. Jellyfin expects Movie (Year)/file.";
            return;
        }

        row.Movie = GetOrAdd(movies, folder, name =>
        {
            var (title, year) = LibraryFolderMatcher.SplitYear(LibraryFolderMatcher.StripTags(name));
            var added = new Movie { LibraryRoot = root, FolderName = name, Title = title, Year = year, TmdbId = LibraryFolderMatcher.IdTag(name) };
            db.Movies.Add(added);
            return added;
        });
    }

    private static T GetOrAdd<T>(Dictionary<string, T> items, string key, Func<string, T> create)
    {
        if (!items.TryGetValue(key, out var item))
        {
            item = create(key);
            items[key] = item;
        }

        return item;
    }

    /// <summary>The show or movie folder: the first part of the relative path, or null for a file right in the root.</summary>
    private static string? TopFolder(string relativePath) =>
        relativePath.IndexOf('/') is var slash and > 0 ? relativePath[..slash] : null;

    /// <summary>Video files, skipping hidden folders (".mediarenamer-replaced", "@eaDir") and extras folders.</summary>
    private static IEnumerable<FileInfo> EnumerateVideos(DirectoryInfo folder)
    {
        var options = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.System };
        foreach (var file in folder.EnumerateFiles("*", options))
        {
            if (VideoExtensions.Contains(file.Extension) && !file.Name.StartsWith('.') && !CreditlessVideo().IsMatch(Path.GetFileNameWithoutExtension(file.Name)))
            {
                yield return file;
            }
        }

        foreach (var sub in folder.EnumerateDirectories("*", options))
        {
            if (sub.Name.StartsWith('.') || sub.Name.StartsWith('@') || ExtrasFolders.Contains(sub.Name))
            {
                continue;
            }

            foreach (var file in EnumerateVideos(sub))
            {
                yield return file;
            }
        }
    }

    /// <summary>"NCOP", "NCED2", "[Group] NC ED 1v2", "OP", "ED3": creditless openings and endings next to the episodes.</summary>
    [GeneratedRegex(@"^(?:\[[^\]]*\][ ._-]*)?(?:nc[ ._-]?)?(?:op|ed)[ ._-]?\d{0,2}(?:v\d)?$", RegexOptions.IgnoreCase)]
    private static partial Regex CreditlessVideo();
}
