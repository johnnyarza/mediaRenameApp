using MediaRenamer.Tracker.Data;
using Microsoft.EntityFrameworkCore;

namespace MediaRenamer.Tracker.Jellyfin;

/// <summary>
/// Keeps the watched state in step with Jellyfin, matching items by TMDB id + season + episode (not by path):
/// writes changes made in the app, reads the rest, and restores the state of items Jellyfin re-created after a rename.
/// </summary>
public sealed class WatchSync(TrackerDbContext db, JellyfinConnection connection, JellyfinClient client, JellyfinState state, TimeProvider time)
{
    /// <returns>Null when Jellyfin isn't connected.</returns>
    public async Task<SyncCounts?> SyncAsync(CancellationToken cancellationToken)
    {
        if (await connection.GetSessionAsync(cancellationToken) is not { } session)
        {
            return null;
        }

        try
        {
            state.SawVersion(await client.GetVersionAsync(session.Address, cancellationToken)); // Jellyfin may have been updated.
            var written = await WritePendingAsync(session, cancellationToken);
            var (read, restored) = await ReadAsync(session, cancellationToken);
            state.Synced(time.GetUtcNow(), null);
            return new SyncCounts(read, written, restored);
        }
        catch (JellyfinException ex)
        {
            state.Synced(time.GetUtcNow(), ex.Message);
            throw;
        }
        finally
        {
            await db.SaveChangesAsync(CancellationToken.None);
        }
    }

    /// <summary>Marks one episode or movie watched or not, in the database and (when it can) in Jellyfin right away.</summary>
    /// <returns>How many are still waiting for Jellyfin (not reachable, or the item isn't matched yet): written at the next sync.</returns>
    public Task<int> SetWatchedAsync(IWatchable item, bool watched, CancellationToken cancellationToken) =>
        SetWatchedAsync([item], watched, cancellationToken);

    /// <summary>Marks several at once ("Mark season watched").</summary>
    public async Task<int> SetWatchedAsync(IReadOnlyList<IWatchable> items, bool watched, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        foreach (var item in items)
        {
            item.Watched = watched;
            item.WatchedAt = watched ? now : null;
            item.PositionTicks = 0;
            item.WatchPending = true;
        }

        await db.SaveChangesAsync(cancellationToken);

        var inJellyfin = items.Where(i => i.JellyfinId is not null).ToList();
        if (inJellyfin.Count == 0 || await connection.GetSessionAsync(cancellationToken) is not { } session)
        {
            return items.Count;
        }

        try
        {
            foreach (var item in inJellyfin)
            {
                await WriteAsync(session, item, cancellationToken);
            }
        }
        catch (JellyfinException)
        {
            // The rest stays pending: the next sync writes it.
        }
        finally
        {
            await db.SaveChangesAsync(CancellationToken.None);
        }

        return items.Count(i => i.WatchPending);
    }

    private async Task<int> WritePendingAsync(JellyfinSession session, CancellationToken cancellationToken)
    {
        var pending = (await db.Episodes.Where(e => e.WatchPending && e.JellyfinId != null).ToListAsync(cancellationToken)).Cast<IWatchable>()
            .Concat(await db.Movies.Where(m => m.WatchPending && m.JellyfinId != null).ToListAsync(cancellationToken))
            .ToList();
        foreach (var item in pending)
        {
            await WriteAsync(session, item, cancellationToken);
        }

        return pending.Count;
    }

    /// <summary>
    /// Writes a pending tick. When Jellyfin no longer has the item (re-created after a rename), the old id is dropped and the
    /// tick stays pending: reading matches the new item by TMDB id and writes it there.
    /// </summary>
    private async Task WriteAsync(JellyfinSession session, IWatchable item, CancellationToken cancellationToken)
    {
        if (await client.SetPlayedAsync(session, item.JellyfinId!, item.Watched, cancellationToken))
        {
            item.WatchPending = false;
        }
        else
        {
            item.JellyfinId = null;
        }
    }

    private async Task<(int Read, int Restored)> ReadAsync(JellyfinSession session, CancellationToken cancellationToken)
    {
        // Shows and movies are found by folder name (the same on the disk and in Jellyfin), else by TMDB id: Jellyfin's
        // entry has no TMDB id when its details came from another source (TVDB, AniDB).
        var series = new ItemFinder(await client.GetItemsAsync(session, "Series", cancellationToken));
        var movieFinder = new ItemFinder(await client.GetItemsAsync(session, "Movie", cancellationToken));
        var episodesByKey = new Dictionary<(string SeriesId, int Season, int Episode), JellyfinItem>();
        foreach (var item in await client.GetItemsAsync(session, "Episode", cancellationToken))
        {
            if (item is { SeriesId: { } seriesId, Season: { } season, Episode: { } first })
            {
                for (var number = first; number <= (item.EpisodeEnd ?? first); number++)
                {
                    episodesByKey.TryAdd((seriesId, season, number), item);
                }
            }
        }

        // Shows and movies added by hand have nothing in Jellyfin until their files arrive (then they are joined to the scanned one).
        var episodes = await db.Episodes.Where(e => !e.Season.Series.AddedByHand)
            .Select(e => new { Episode = e, e.Season.Series.FolderName, e.Season.Series.TmdbId, Season = e.Season.Number })
            .ToListAsync(cancellationToken);
        var movies = await db.Movies.Where(m => !m.AddedByHand).ToListAsync(cancellationToken);

        var matches = episodes
            .Select(e => (Item: (IWatchable)e.Episode, Found: series.FindAll(e.FolderName!, e.TmdbId)
                .Select(show => episodesByKey.GetValueOrDefault((show.Id, e.Season, e.Episode.Number)))
                .FirstOrDefault(found => found is not null)))
            .Concat(movies.Select(m => (Item: (IWatchable)m, Found: movieFinder.Find(m.FolderName!, m.TmdbId))))
            .Where(m => m.Found is not null)
            .ToList();

        var restored = 0;
        foreach (var (item, found) in matches)
        {
            if (await ApplyAsync(session, item, found!, cancellationToken))
            {
                restored++;
            }
        }

        return (matches.Count, restored);
    }

    /// <returns>True when the state was written back to a re-created item.</returns>
    private async Task<bool> ApplyAsync(JellyfinSession session, IWatchable item, JellyfinItem found, CancellationToken cancellationToken)
    {
        if (item.WatchPending)
        {
            // Ticked before the item was matched (or after Jellyfin re-created it): match it and write the tick now.
            if (item.JellyfinId != found.Id)
            {
                item.JellyfinId = found.Id;
                await WriteAsync(session, item, cancellationToken);
            }

            return false;
        }

        var recreated = item.JellyfinId is { } old && old != found.Id;
        item.JellyfinId = found.Id;
        if (recreated && found.IsFresh && (item.Watched || item.PositionTicks > 0))
        {
            await client.SetUserDataAsync(session, found.Id, item.Watched, item.PositionTicks, cancellationToken);
            return true;
        }

        item.Watched = found.Played;
        item.WatchedAt = found.Played ? found.LastPlayed : null;
        item.PositionTicks = found.PositionTicks;
        return false;
    }
}
