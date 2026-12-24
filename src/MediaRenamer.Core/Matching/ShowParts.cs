using MediaRenamer.Core.Metadata;

namespace MediaRenamer.Core.Matching;

/// <summary>Places another source's entry inside a TMDB show, by the day its first episode aired.</summary>
public static class ShowParts
{
    /// <summary>Air dates may differ by a day or two between sources (time zones, a first airing elsewhere).</summary>
    private const int DaysApart = 3;

    /// <summary>
    /// The TMDB season and episode that aired when <paramref name="listing"/> started; null when no episode did. With only
    /// a year known, the one season that started that year, from its first episode.
    /// </summary>
    public static async Task<ShowPart?> FindAsync(
        ShowDetails show, OtherListing listing, string source,
        Func<int, CancellationToken, Task<SeasonDetails>> getSeason, CancellationToken cancellationToken = default)
    {
        var title = listing.Titles[0];
        var seasons = show.Seasons.Where(s => s.Number > 0 && s.EpisodeCount > 0).OrderBy(s => s.Number).ToList();
        if (listing.StartDate is not { } start)
        {
            List<SeasonSummary> thatYear = [.. seasons.Where(s => s.AirDate?.Year == listing.Year)];
            return listing.Year is not null && thatYear.Count == 1 ? new ShowPart(thatYear[0].Number, 1, title, source) : null;
        }

        // The last season begun by then holds the episode; one starting a few days later may be it too.
        var latest = start.AddDays(DaysApart);
        List<SeasonSummary> candidates = [.. seasons.Where(s => s.AirDate <= latest).OrderByDescending(s => s.AirDate).Take(2)];
        foreach (var summary in candidates)
        {
            var season = await getSeason(summary.Number, cancellationToken).ConfigureAwait(false);
            var episode = season.Episodes
                .Where(e => e.Number > 0 && e.AirDate is { } aired && Math.Abs(aired.DayNumber - start.DayNumber) <= DaysApart)
                .OrderBy(e => Math.Abs(e.AirDate!.Value.DayNumber - start.DayNumber))
                .ThenBy(e => e.Number)
                .FirstOrDefault();
            if (episode is not null)
            {
                return new ShowPart(summary.Number, episode.Number, title, source);
            }
        }

        return null;
    }
}
