using MediaRenamer.Core.Metadata;
using MediaRenamer.Tracker.Data;
using Microsoft.EntityFrameworkCore;

namespace MediaRenamer.Tracker.Library;

/// <summary>Fetches seasons, episodes and air dates from TMDB for matched shows that are due (<see cref="RefreshPolicy"/>).</summary>
public sealed class SeriesRefresher(TrackerDbContext db, IMetadataProvider provider, TimeProvider time)
{
    /// <returns>How many shows were refreshed.</returns>
    public async Task<int> RefreshDueAsync(CancellationToken cancellationToken)
    {
        var nowUtc = time.GetUtcNow().UtcDateTime;
        var today = DateOnly.FromDateTime(time.GetLocalNow().DateTime);
        var due = (await db.Series.Where(s => s.TmdbId != null).ToListAsync(cancellationToken))
            .Where(s => RefreshPolicy.IsDue(s.Status, s.NextAirDate, s.RefreshedAt, nowUtc, today))
            .ToList();

        foreach (var series in due)
        {
            await RefreshAsync(series, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
        }

        return due.Count;
    }

    private async Task RefreshAsync(Series series, CancellationToken cancellationToken)
    {
        var show = await provider.GetShowAsync(series.TmdbId!.Value, cancellationToken);
        await db.Entry(series).Collection(s => s.Seasons).Query().Include(s => s.Episodes).LoadAsync(cancellationToken);

        series.Title = show.Name;
        series.Year = show.Year;
        series.Status = show.Status;
        series.NextAirDate = show.NextEpisodeAirDate;
        series.PosterUrl = show.PosterUrl?.ToString();

        foreach (var summary in show.Seasons)
        {
            var details = await provider.GetSeasonAsync(show.Id, summary.Number, cancellationToken);
            var season = series.Seasons.FirstOrDefault(s => s.Number == summary.Number);
            if (season is null)
            {
                season = new Season { Number = summary.Number, Name = summary.Name, Monitored = summary.Number > 0 };
                series.Seasons.Add(season);
            }

            season.Name = details.Name;
            foreach (var info in details.Episodes)
            {
                var episode = season.Episodes.FirstOrDefault(e => e.Number == info.Number);
                if (episode is null)
                {
                    episode = new Episode { Number = info.Number, Title = info.Title };
                    season.Episodes.Add(episode);
                }

                episode.Title = info.Title;
                episode.AirDate = info.AirDate;
            }

            var numbers = details.Episodes.Select(e => e.Number).ToHashSet();
            db.Episodes.RemoveRange(season.Episodes.Where(e => !numbers.Contains(e.Number)));
            season.Episodes.RemoveAll(e => !numbers.Contains(e.Number));
        }

        var seasonNumbers = show.Seasons.Select(s => s.Number).ToHashSet();
        db.Seasons.RemoveRange(series.Seasons.Where(s => !seasonNumbers.Contains(s.Number)));
        series.Seasons.RemoveAll(s => !seasonNumbers.Contains(s.Number));

        series.RefreshedAt = time.GetUtcNow().UtcDateTime;
    }
}
