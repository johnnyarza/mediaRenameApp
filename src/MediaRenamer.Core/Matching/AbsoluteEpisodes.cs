using MediaRenamer.Core.Metadata;

namespace MediaRenamer.Core.Matching;

/// <summary>Turns anime episode numbers counted from the first episode ("- 105") into season and episode.</summary>
public static class AbsoluteEpisodes
{
    /// <summary>
    /// Walks the regular seasons in order (specials don't count) until <paramref name="absolute"/> falls inside one.
    /// </summary>
    /// <returns>Season and episode, or null when the show doesn't have that many episodes (yet).</returns>
    public static (int Season, int Episode)? ToSeasonal(int absolute, IReadOnlyList<SeasonSummary> seasons)
    {
        if (absolute < 1)
        {
            return null;
        }

        var remaining = absolute;
        foreach (var season in seasons.Where(s => s.Number > 0).OrderBy(s => s.Number))
        {
            if (remaining <= season.EpisodeCount)
            {
                return (season.Number, remaining);
            }

            remaining -= season.EpisodeCount;
        }

        return null;
    }

    /// <summary>The absolute number of an episode: the opposite of <see cref="ToSeasonal"/>.</summary>
    public static int? ToAbsolute(int season, int episode, IReadOnlyList<SeasonSummary> seasons)
    {
        if (season < 1)
        {
            return null;
        }

        var before = seasons.Where(s => s.Number > 0 && s.Number < season).Sum(s => s.EpisodeCount);
        return before + episode;
    }
}
