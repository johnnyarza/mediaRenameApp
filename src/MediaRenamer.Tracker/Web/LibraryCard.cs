using MediaRenamer.Core.Tracking;

namespace MediaRenamer.Tracker.Web;

/// <summary>One poster card on the Library page: a show or a movie.</summary>
/// <param name="Kind">"TV", "Anime" or "Movie".</param>
/// <param name="SeriesId">Set for shows (the card opens the show), null for movies.</param>
/// <param name="MovieId">Set for movies (the card has a watched tick), null for shows.</param>
/// <param name="AddedByHand">Added on the Library page, with no files in the library.</param>
public sealed record LibraryCard(
    string Title,
    int? Year,
    string Kind,
    string? PosterUrl,
    int? SeriesId,
    int? MovieId,
    string? Badge,
    BadgeTone BadgeTone,
    string Info,
    int WatchedPercent,
    string WatchedText,
    bool Watched,
    bool HasMissing,
    bool IsAiring,
    bool NotFinished,
    DateOnly? NextAirDate,
    int Missing,
    int? TmdbId = null,
    bool AddedByHand = false)
{
    public const string NotInLibrary = "Not in the library";

    public static LibraryCard Of(SeriesSummary show, DateOnly today)
    {
        var kind = show.Library == "Anime" ? "Anime" : "TV";
        var airing = show.Status == "Returning Series" || show.NextAirDate >= today;
        var (badge, tone) = show switch
        {
            { Problem: not null } => ("Not matched", BadgeTone.Warning),
            { AddedByHand: true } => (NotInLibrary, BadgeTone.Neutral),
            { Missing: > 0 } => ($"{show.Missing} missing", BadgeTone.Danger),
            { NextAirDate: { } next } when next >= today => ($"Next: {AirDateText.Format(next, today)}", BadgeTone.Info),
            { InLibrary: > 0, Upcoming: 0 } => ("Complete", BadgeTone.Success),
            _ => ((string?)null, BadgeTone.Neutral),
        };
        var info = string.Join(" · ", new[] { show.Year?.ToString(), kind, StatusText(show.Status) }.Where(s => !string.IsNullOrEmpty(s)));

        // A show added by hand has no files: its progress counts the aired episodes.
        var (of, none) = show.AddedByHand ? (show.Aired, "No episodes aired yet") : (show.InLibrary, "No episodes in the library");
        var percent = of == 0 ? 0 : (int)Math.Round(100.0 * show.Watched / of);
        var watchedText = of == 0 ? none : $"{show.Watched:N0} of {of:N0} watched";
        return new LibraryCard(show.Title, show.Year, kind, show.PosterUrl, show.Id, null, badge, tone, info, percent, watchedText,
            of > 0 && show.Watched == of, show.Missing > 0, airing, show.Watched < of,
            show.NextAirDate >= today ? show.NextAirDate : null, show.Missing, show.TmdbId, show.AddedByHand);
    }

    public static LibraryCard Of(MovieItem movie)
    {
        var (badge, tone) = movie switch
        {
            { Problem: not null } => ("Not matched", BadgeTone.Warning),
            { Watched: true } => ("Watched", BadgeTone.Neutral),
            { AddedByHand: true } => (NotInLibrary, BadgeTone.Neutral),
            _ => ("Movie", BadgeTone.Neutral),
        };
        var info = movie.Year is { } year ? $"{year} · Movie" : "Movie";
        var where = movie.AddedByHand ? " · not in the library" : movie.InJellyfin ? "" : " · not found in Jellyfin";
        return new LibraryCard(movie.Title, movie.Year, "Movie", movie.PosterUrl, null, movie.Id, badge, tone, info,
            movie.Watched ? 100 : 0, (movie.Watched ? "Watched" : "Not watched") + where,
            movie.Watched, false, false, !movie.Watched, null, 0, movie.TmdbId, movie.AddedByHand);
    }

    /// <summary>TMDB's status in a word: "Returning Series" is "Airing".</summary>
    public static string? StatusText(string? status) => status switch
    {
        "Returning Series" => "Airing",
        "In Production" => "In production",
        null or "" => null,
        _ => status,
    };
}
