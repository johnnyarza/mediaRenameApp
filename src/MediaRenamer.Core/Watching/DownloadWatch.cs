using MediaRenamer.Core.Music;

namespace MediaRenamer.Core.Watching;

/// <summary>
/// Looks at the watched folders and tells which new files are done downloading: a file counts once it has stayed the same
/// size and last write time for <see cref="SettleTime"/>. Torrent clients often reserve a file's full size from the start,
/// so size alone isn't enough; their own extension for unfinished files (<see cref="WatchFolderLister"/>) is the surest sign.
/// </summary>
/// <param name="list">Lists a folder's video files; throws <see cref="IOException"/> when it can't be read.</param>
public sealed class DownloadWatch(WatchLedger ledger, Func<string, IReadOnlyList<WatchedFile>> list, TimeProvider time)
{
    public static readonly TimeSpan SettleTime = TimeSpan.FromMinutes(2);

    /// <summary>
    /// For "Check now": the user asked, so a file that stayed the same between two looks this far apart is finished
    /// (a download still running writes its file every second or so).
    /// </summary>
    public static readonly TimeSpan QuickSettleTime = TimeSpan.FromSeconds(5);

    // New files by path: how they looked when first seen that way, and since when.
    private readonly Dictionary<string, (WatchedFile File, DateTimeOffset Since)> _settling = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// One look. A folder seen for the first time is only noted: its files from before are left alone. Files found
    /// finished must be recorded with <see cref="WatchLedger.Record"/> once handed over, or they come back next time.
    /// </summary>
    /// <param name="quick">"Check now": files count as finished after <see cref="QuickSettleTime"/> instead.</param>
    public WatchRound Look(IEnumerable<string> folders, bool quick = false)
    {
        var settleTime = quick ? QuickSettleTime : SettleTime;
        var now = time.GetUtcNow();
        var present = new Dictionary<string, WatchedFile>(StringComparer.OrdinalIgnoreCase);
        var downloading = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // Album folders with a track still coming.
        var unread = false;
        var unfinished = 0;
        foreach (var folder in folders.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            IReadOnlyList<WatchedFile> files;
            try
            {
                files = list(folder);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                unread = true; // The NAS is off or the folder is gone: try again at the next look.
                continue;
            }

            if (!ledger.HasStarted(folder))
            {
                // Files still being written when the watch starts are new downloads; the rest were there before.
                ledger.Start(folder, files.Where(f => !f.IsUnfinished && now - f.LastWriteUtc >= SettleTime), now);
            }

            foreach (var file in files)
            {
                if (file.IsUnfinished)
                {
                    unfinished++;
                    downloading.Add(AlbumGrouping.AlbumFolder(file.Path));
                }
                else
                {
                    present.TryAdd(file.Path, file);
                }
            }
        }

        if (!unread)
        {
            ledger.Tidy(present.Values, now);
        }

        var finished = new List<WatchedFile>();
        var settling = false;
        foreach (var file in present.Values.Where(f => !ledger.IsHandled(f)))
        {
            if (_settling.TryGetValue(file.Path, out var seen) && seen.File == file)
            {
                if (now - seen.Since >= settleTime)
                {
                    finished.Add(file);
                    continue;
                }
            }
            else
            {
                _settling[file.Path] = (file, now);
            }

            settling = true;
            if (file.IsMusic)
            {
                downloading.Add(AlbumGrouping.AlbumFolder(file.Path));
            }
        }

        if (finished.RemoveAll(f => f.IsMusic && downloading.Contains(AlbumGrouping.AlbumFolder(f.Path))) > 0)
        {
            settling = true;
        }

        foreach (var gone in _settling.Keys.Where(p => !present.ContainsKey(p)).ToList())
        {
            _settling.Remove(gone);
        }

        return new WatchRound(finished, settling) { Downloading = unfinished, Unreadable = unread };
    }
}
