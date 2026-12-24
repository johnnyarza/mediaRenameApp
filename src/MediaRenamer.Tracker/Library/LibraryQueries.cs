using System.Linq.Expressions;
using MediaRenamer.Core.Tracking;
using MediaRenamer.Tracker.Data;
using Microsoft.EntityFrameworkCore;

namespace MediaRenamer.Tracker.Library;

/// <summary>What the API shows: shows with counts, missing and upcoming episodes, things that need attention.</summary>
public sealed class LibraryQueries(TrackerDbContext db, TimeProvider time)
{
    private DateOnly Today => DateOnly.FromDateTime(time.GetLocalNow().DateTime);

    public async Task<IReadOnlyList<SeriesSummary>> SeriesAsync(CancellationToken cancellationToken)
    {
        var episodes = (await EpisodesAsync(_ => true, cancellationToken)).ToLookup(e => e.SeriesId);
        var series = await db.Series.AsNoTracking().OrderBy(s => s.Title).ToListAsync(cancellationToken);
        return [.. series.Select(s => Summary(s, episodes[s.Id]))];
    }

    public async Task<SeriesDetail?> SeriesDetailAsync(int id, CancellationToken cancellationToken)
    {
        var series = await db.Series.AsNoTracking().Include(s => s.Seasons)
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);
        if (series is null)
        {
            return null;
        }

        var episodes = await EpisodesAsync(e => e.Season.SeriesId == id, cancellationToken);
        var seasons = series.Seasons.OrderBy(s => s.Number == 0 ? int.MaxValue : s.Number)
            .Select(s => new SeasonItem(s.Number, s.Name, s.Monitored, [.. episodes.Where(e => e.Season == s.Number).OrderBy(e => e.Number)]))
            .ToList();
        return new SeriesDetail(Summary(series, episodes), seasons);
    }

    /// <summary>Aired, monitored episodes without a file, by show.</summary>
    public Task<IReadOnlyList<EpisodeItem>> MissingAsync(CancellationToken cancellationToken) =>
        MissingAsync(includeUnmonitored: false, cancellationToken);

    /// <param name="includeUnmonitored">Also aired episodes without a file that are turned off (state NotMonitored).</param>
    public async Task<IReadOnlyList<EpisodeItem>> MissingAsync(bool includeUnmonitored, CancellationToken cancellationToken)
    {
        var today = Today;
        var episodes = await EpisodesAsync(
            e => !e.Files.Any() && !e.Season.Series.AddedByHand && (includeUnmonitored || (e.Monitored && e.Season.Monitored)) && e.AirDate != null && e.AirDate <= today,
            cancellationToken);
        return [.. episodes.OrderBy(e => e.SeriesTitle).ThenBy(e => e.Season).ThenBy(e => e.Number)];
    }

    /// <summary>Episodes airing in the next <paramref name="days"/> days, soonest first.</summary>
    public async Task<IReadOnlyList<EpisodeItem>> UpcomingAsync(int days, CancellationToken cancellationToken)
    {
        var today = Today;
        var last = today.AddDays(days);
        var episodes = await EpisodesAsync(e => e.AirDate > today && e.AirDate <= last, cancellationToken);
        return [.. episodes.OrderBy(e => e.AirDate).ThenBy(e => e.SeriesTitle).ThenBy(e => e.Season).ThenBy(e => e.Number)];
    }

    /// <summary>The monitored episodes airing from <paramref name="from"/> to <paramref name="to"/> (Upcoming, Calendar view).</summary>
    public async Task<IReadOnlyList<EpisodeItem>> CalendarAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var episodes = await EpisodesAsync(e => e.AirDate >= from && e.AirDate <= to, cancellationToken);
        return [.. episodes.Where(e => e.State != EpisodeState.NotMonitored).OrderBy(e => e.AirDate).ThenBy(e => e.SeriesTitle).ThenBy(e => e.Season).ThenBy(e => e.Number)];
    }

    /// <summary>Episodes that aired from <paramref name="from"/> to <paramref name="to"/> and no notification has mentioned yet.</summary>
    public Task<List<EpisodeItem>> NotNotifiedAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken) =>
        EpisodesAsync(e => e.AirDate >= from && e.AirDate <= to && e.NotifiedAt == null, cancellationToken);

    /// <summary>The newest notifications made after the one with id <paramref name="after"/> (0: all), newest first.</summary>
    public async Task<IReadOnlyList<NotificationItem>> NotificationsAsync(int after, int take, CancellationToken cancellationToken) =>
        await db.Notifications.AsNoTracking().Where(n => n.Id > after).OrderByDescending(n => n.Id).Take(take)
            .Select(n => new NotificationItem(n.Id, n.CreatedAt, n.Title, n.Body, n.SeriesId))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<MovieItem>> MoviesAsync(CancellationToken cancellationToken) =>
        await db.Movies.AsNoTracking().OrderBy(m => m.Title)
            .Select(m => new MovieItem(m.Id, m.Title, m.Year, m.TmdbId, m.FolderName, m.Files.Count, m.MatchProblem, m.Watched, m.PosterUrl,
                m.JellyfinId != null, m.AddedByHand))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<AttentionItem>> AttentionAsync(CancellationToken cancellationToken)
    {
        var series = await db.Series.AsNoTracking().Where(s => s.MatchProblem != null)
            .Select(s => new AttentionItem(s.Kind.ToString(), s.FolderName ?? s.Title, s.MatchProblem!)).ToListAsync(cancellationToken);
        var movies = await db.Movies.AsNoTracking().Where(m => m.MatchProblem != null)
            .Select(m => new AttentionItem("Movies", m.FolderName ?? m.Title, m.MatchProblem!)).ToListAsync(cancellationToken);
        var files = await db.MediaFiles.AsNoTracking().Where(f => f.Problem != null)
            .Select(f => new AttentionItem(f.LibraryRoot.Kind.ToString(), f.RelativePath, f.Problem!)).ToListAsync(cancellationToken);
        return [.. series.Concat(movies).Concat(files).OrderBy(a => a.Library).ThenBy(a => a.Path, StringComparer.OrdinalIgnoreCase)];
    }

    private static SeriesSummary Summary(Series s, IEnumerable<EpisodeItem> episodes)
    {
        var counts = episodes.CountBy(e => e.State).ToDictionary();
        return new SeriesSummary(s.Id, s.Title, s.Year, s.TmdbId, s.Kind.ToString(), s.FolderName, s.Status, s.NextAirDate,
            counts.GetValueOrDefault(EpisodeState.InLibrary), counts.GetValueOrDefault(EpisodeState.Missing),
            counts.GetValueOrDefault(EpisodeState.Upcoming), s.MatchProblem,
            episodes.Count(e => e.Watched && e.State is EpisodeState.InLibrary or EpisodeState.Aired), s.PosterUrl,
            counts.GetValueOrDefault(EpisodeState.Aired), s.AddedByHand);
    }

    private async Task<List<EpisodeItem>> EpisodesAsync(Expression<Func<Episode, bool>> filter, CancellationToken cancellationToken)
    {
        var rows = await db.Episodes.AsNoTracking().Where(filter)
            .Select(e => new
            {
                e.Id,
                e.Season.SeriesId,
                SeriesTitle = e.Season.Series.Title,
                Season = e.Season.Number,
                e.Number,
                e.Title,
                e.AirDate,
                Monitored = e.Monitored && e.Season.Monitored,
                HasFile = e.Files.Any(),
                e.Watched,
                File = e.Files.Select(f => f.MediaFile.RelativePath).FirstOrDefault(),
                InJellyfin = e.JellyfinId != null,
                e.Season.Series.PosterUrl,
                e.Season.Series.Kind,
                e.Season.Series.AddedByHand,
            })
            .ToListAsync(cancellationToken);
        var today = Today;
        return [.. rows.Select(r => new EpisodeItem(r.Id, r.SeriesId, r.SeriesTitle, r.Season, r.Number, r.Title, r.AirDate,
            EpisodeStateRules.Of(r.HasFile, r.Monitored, r.AirDate, today, r.AddedByHand), r.Watched,
            r.File is null ? null : Path.GetFileName(r.File), r.InJellyfin, r.PosterUrl, r.Kind.ToString()))];
    }
}
