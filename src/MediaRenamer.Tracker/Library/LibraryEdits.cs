using MediaRenamer.Core.Library;
using MediaRenamer.Tracker.Data;
using MediaRenamer.Tracker.Jellyfin;
using Microsoft.EntityFrameworkCore;

namespace MediaRenamer.Tracker.Library;

/// <summary>
/// What the web pages change: watched ticks, monitored seasons, "Refresh from TMDB", shows and movies added by hand.
/// </summary>
public sealed class LibraryEdits(TrackerDbContext db, WatchSync sync, LibraryWorker worker, TimeProvider time)
{
    /// <summary>
    /// Unaired episodes can't be marked watched; episodes already in that state are left alone. Ticks of shows added by hand
    /// stay here (nothing in Jellyfin to write to).
    /// </summary>
    public async Task<WatchedResult> SetEpisodesWatchedAsync(IReadOnlyCollection<int> ids, bool watched, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(time.GetLocalNow().DateTime);
        var episodes = await db.Episodes.Include(e => e.Season).ThenInclude(s => s.Series)
            .Where(e => ids.Contains(e.Id) && e.Watched != watched).ToListAsync(cancellationToken);
        if (watched)
        {
            episodes.RemoveAll(e => e.AirDate is null || e.AirDate > today);
        }

        var byHand = episodes.Where(e => e.Season.Series.AddedByHand).ToList();
        foreach (var episode in byHand)
        {
            SetLocally(episode, watched);
        }

        await db.SaveChangesAsync(cancellationToken);
        var scanned = episodes.Except(byHand).ToList();
        var waiting = scanned.Count == 0 ? 0 : await sync.SetWatchedAsync([.. scanned], watched, cancellationToken);
        return new WatchedResult(episodes.Count, waiting);
    }

    public async Task<WatchedResult> SetMovieWatchedAsync(int id, bool watched, CancellationToken cancellationToken)
    {
        if (await db.Movies.FindAsync([id], cancellationToken) is not { } movie || movie.Watched == watched)
        {
            return new WatchedResult(0, 0);
        }

        if (movie.AddedByHand)
        {
            SetLocally(movie, watched);
            await db.SaveChangesAsync(cancellationToken);
            return new WatchedResult(1, 0);
        }

        return new WatchedResult(1, await sync.SetWatchedAsync(movie, watched, cancellationToken));
    }

    /// <summary>Episodes of unmonitored seasons don't count as missing.</summary>
    public async Task SetSeasonMonitoredAsync(int seriesId, int seasonNumber, bool monitored, CancellationToken cancellationToken)
    {
        await db.Seasons.Where(s => s.SeriesId == seriesId && s.Number == seasonNumber)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Monitored, monitored), cancellationToken);
    }

    /// <summary>"Unmonitor" on the Missing page: the episodes stop counting as missing. Turning one on also turns on its season.</summary>
    public async Task SetEpisodesMonitoredAsync(IReadOnlyCollection<int> ids, bool monitored, CancellationToken cancellationToken)
    {
        await db.Episodes.Where(e => ids.Contains(e.Id))
            .ExecuteUpdateAsync(e => e.SetProperty(x => x.Monitored, monitored), cancellationToken);
        if (monitored)
        {
            await db.Seasons.Where(s => s.Episodes.Any(e => ids.Contains(e.Id)))
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.Monitored, true), cancellationToken);
        }
    }

    /// <summary>Fetches the show again from TMDB at the next update, and asks for one now.</summary>
    public async Task RefreshFromTmdbAsync(int seriesId, CancellationToken cancellationToken)
    {
        await db.Series.Where(s => s.Id == seriesId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RefreshedAt, (DateTime?)null), cancellationToken);
        worker.RequestScan();
    }

    /// <summary>
    /// "Add" on the Library page: a show that isn't in the library (watched elsewhere, or wanted later). Its episodes come
    /// from TMDB at the update this asks for. A show already tracked (same TMDB id) isn't added twice.
    /// </summary>
    /// <returns>The show's id, and whether it was added now (false: it was already there).</returns>
    public async Task<(int Id, bool Added)> AddShowAsync(int tmdbId, LibraryKind kind, string title, int? year, string? posterUrl, CancellationToken cancellationToken)
    {
        if (await db.Series.Where(s => s.TmdbId == tmdbId).Select(s => (int?)s.Id).FirstOrDefaultAsync(cancellationToken) is { } existing)
        {
            return (existing, false);
        }

        var series = new Series { AddedByHand = true, Kind = kind, TmdbId = tmdbId, Title = title, Year = year, PosterUrl = posterUrl };
        db.Series.Add(series);
        await db.SaveChangesAsync(cancellationToken);
        worker.RequestScan();
        return (series.Id, true);
    }

    /// <summary>"Add" on the Library page for a movie; one already tracked (same TMDB id) isn't added twice.</summary>
    /// <returns>The movie's id, and whether it was added now.</returns>
    public async Task<(int Id, bool Added)> AddMovieAsync(int tmdbId, string title, int? year, string? posterUrl, CancellationToken cancellationToken)
    {
        if (await db.Movies.Where(m => m.TmdbId == tmdbId).Select(m => (int?)m.Id).FirstOrDefaultAsync(cancellationToken) is { } existing)
        {
            return (existing, false);
        }

        // Title, year and poster come from the search, so the movie needs no fetch of its own.
        var movie = new Movie { AddedByHand = true, TmdbId = tmdbId, Title = title, Year = year, PosterUrl = posterUrl, RefreshedAt = time.GetUtcNow().UtcDateTime };
        db.Movies.Add(movie);
        await db.SaveChangesAsync(cancellationToken);
        return (movie.Id, true);
    }

    /// <summary>Removes a show added by hand, with its ticks. Scanned shows can't be removed here (they go with their folder).</summary>
    public async Task<bool> RemoveShowAsync(int id, CancellationToken cancellationToken) =>
        await db.Series.Where(s => s.Id == id && s.AddedByHand).ExecuteDeleteAsync(cancellationToken) > 0;

    /// <summary>Removes a movie added by hand.</summary>
    public async Task<bool> RemoveMovieAsync(int id, CancellationToken cancellationToken) =>
        await db.Movies.Where(m => m.Id == id && m.AddedByHand).ExecuteDeleteAsync(cancellationToken) > 0;

    private void SetLocally(IWatchable item, bool watched)
    {
        item.Watched = watched;
        item.WatchedAt = watched ? time.GetUtcNow().UtcDateTime : null;
        item.PositionTicks = 0;
        item.WatchPending = false;
    }
}
