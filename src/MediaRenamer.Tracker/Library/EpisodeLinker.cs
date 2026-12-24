using System.Globalization;
using MediaRenamer.Core.Matching;
using MediaRenamer.Core.Metadata;
using MediaRenamer.Tracker.Data;
using Microsoft.EntityFrameworkCore;

namespace MediaRenamer.Tracker.Library;

/// <summary>Links files to the episodes their names point at. Files that point at episodes TMDB doesn't have need attention.</summary>
public sealed class EpisodeLinker(TrackerDbContext db)
{
    public async Task LinkAsync(CancellationToken cancellationToken)
    {
        var allSeries = await db.Series
            .Where(s => s.Seasons.Any())
            .Include(s => s.Seasons).ThenInclude(s => s.Episodes)
            .Include(s => s.Files).ThenInclude(f => f.Episodes)
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

        foreach (var series in allSeries)
        {
            Link(series);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private void Link(Series series)
    {
        var episodes = series.Seasons
            .SelectMany(s => s.Episodes.Select(e => (Season: s.Number, Episode: e)))
            .ToDictionary(x => (x.Season, x.Episode.Number), x => x.Episode);
        var seasons = series.Seasons
            .Select(s => new SeasonSummary(s.Number, s.Name, s.Episodes.Count, null))
            .ToList();

        foreach (var file in series.Files.Where(f => f.ParsedEpisodes is not null))
        {
            var wanted = new List<Episode>();
            var notFound = new List<string>();
            foreach (var number in file.ParsedEpisodes!.Split(',').Select(n => int.Parse(n, CultureInfo.InvariantCulture)))
            {
                var key = file.ParsedSeason is { } season ? (season, number) : AbsoluteEpisodes.ToSeasonal(number, seasons);
                if (key is { } k && episodes.TryGetValue(k, out var episode))
                {
                    wanted.Add(episode);
                }
                else
                {
                    notFound.Add(file.ParsedSeason is { } s ? $"S{s:00}E{number:00}" : $"episode {number}");
                }
            }

            file.Problem = notFound.Count == 0 ? null : $"{string.Join(", ", notFound)} isn't on TMDB for {series.Title}.";

            var wantedIds = wanted.Select(e => e.Id).ToHashSet();
            var linkedIds = file.Episodes.Select(l => l.EpisodeId).ToHashSet();
            db.EpisodeFiles.RemoveRange(file.Episodes.Where(l => !wantedIds.Contains(l.EpisodeId)));
            foreach (var episode in wanted.Where(e => !linkedIds.Contains(e.Id)))
            {
                db.EpisodeFiles.Add(new EpisodeFile { Episode = episode, MediaFile = file });
            }
        }
    }
}
