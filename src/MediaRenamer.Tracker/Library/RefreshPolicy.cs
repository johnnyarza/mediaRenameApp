namespace MediaRenamer.Tracker.Library;

/// <summary>When a show's seasons and episodes are fetched again from TMDB (PLAN 10.4).</summary>
public static class RefreshPolicy
{
    /// <summary>Ended and canceled shows rarely change.</summary>
    public static readonly TimeSpan Ended = TimeSpan.FromDays(30);

    /// <summary>Shows still airing: about once a day (a little less, so the 6-hour scans don't push it to the next day).</summary>
    public static readonly TimeSpan Airing = TimeSpan.FromHours(20);

    /// <param name="status">TMDB's status ("Ended", "Returning Series"…).</param>
    /// <param name="nextAirDate">TMDB's next episode date at the last refresh.</param>
    /// <param name="refreshedAt">Last refresh (UTC), null when never.</param>
    public static bool IsDue(string? status, DateOnly? nextAirDate, DateTime? refreshedAt, DateTime nowUtc, DateOnly today)
    {
        if (refreshedAt is not { } last)
        {
            return true;
        }

        if (status is "Ended" or "Canceled")
        {
            return nowUtc - last >= Ended;
        }

        // The next episode has aired since the last refresh: its title and the date after it are likely known now.
        if (nextAirDate is { } next && next <= today && DateOnly.FromDateTime(last) <= next)
        {
            return true;
        }

        return nowUtc - last >= Airing;
    }
}
