using MediaRenamer.Tracker.Data;
using Microsoft.EntityFrameworkCore;

namespace MediaRenamer.Tracker.Library;

/// <summary>
/// When the files of a show or movie added by hand arrive in the library, the scan finds them as a new folder. Once that
/// folder is matched to the same TMDB id (and a show has its episodes), the hand-added one is joined to it: its watched
/// ticks move over, marked to be written to Jellyfin like ticks made before a match, and the hand-added copy goes.
/// </summary>
public sealed class HandAddedJoiner(TrackerDbContext db)
{
    /// <returns>How many shows and movies were joined.</returns>
    public async Task<int> JoinAsync(CancellationToken cancellationToken)
    {
        var joined = 0;
        var handShows = await db.Series.Where(s => s.AddedByHand && s.TmdbId != null)
            .Include(s => s.Seasons).ThenInclude(s => s.Episodes).ToListAsync(cancellationToken);
        foreach (var hand in handShows)
        {
            // Only a scanned show that has its episodes: before that there is nowhere to put the ticks.
            var scanned = await db.Series.Where(s => !s.AddedByHand && s.TmdbId == hand.TmdbId && s.RefreshedAt != null)
                .Include(s => s.Seasons).ThenInclude(s => s.Episodes).FirstOrDefaultAsync(cancellationToken);
            if (scanned is null)
            {
                continue;
            }

            var episodes = scanned.Seasons.SelectMany(s => s.Episodes.Select(e => (Season: s.Number, Episode: e)))
                .ToDictionary(x => (x.Season, x.Episode.Number), x => x.Episode);
            foreach (var season in hand.Seasons)
            {
                foreach (var watched in season.Episodes.Where(e => e.Watched))
                {
                    if (episodes.TryGetValue((season.Number, watched.Number), out var episode) && !episode.Watched)
                    {
                        CopyTick(watched, episode);
                    }
                }
            }

            db.Series.Remove(hand);
            joined++;
        }

        foreach (var hand in await db.Movies.Where(m => m.AddedByHand && m.TmdbId != null).ToListAsync(cancellationToken))
        {
            if (await db.Movies.FirstOrDefaultAsync(m => !m.AddedByHand && m.TmdbId == hand.TmdbId, cancellationToken) is not { } scanned)
            {
                continue;
            }

            if (hand.Watched && !scanned.Watched)
            {
                CopyTick(hand, scanned);
            }

            db.Movies.Remove(hand);
            joined++;
        }

        await db.SaveChangesAsync(cancellationToken);
        return joined;
    }

    private static void CopyTick(IWatchable from, IWatchable to)
    {
        to.Watched = true;
        to.WatchedAt = from.WatchedAt;
        to.PositionTicks = 0;
        to.WatchPending = true;
    }
}
