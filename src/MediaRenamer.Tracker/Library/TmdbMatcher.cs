using System.Globalization;
using MediaRenamer.Core.Library;
using MediaRenamer.Core.Matching;
using MediaRenamer.Core.Metadata;
using MediaRenamer.Tracker.Data;
using Microsoft.EntityFrameworkCore;

namespace MediaRenamer.Tracker.Library;

/// <summary>
/// Finds the TMDB id of show and movie folders without a [tmdbid-…] tag, by title and year. Each folder is tried once:
/// an unsure match goes to "Needs attention" and stays there until the folder is renamed (for example with the tag added).
/// A folder tagged [tvdbid-…] or [imdbid-…] is looked up by that id instead, at each scan until TMDB has the show.
/// </summary>
public sealed class TmdbMatcher(TrackerDbContext db, IMetadataProvider provider)
{
    public async Task MatchAsync(CancellationToken cancellationToken)
    {
        try
        {
            foreach (var series in await db.Series
                .Where(s => s.TmdbId == null && (s.MatchProblem == null || s.MatchProblem.StartsWith(NotOnTmdbYet)))
                .ToListAsync(cancellationToken))
            {
                if (series.FolderName is { } folder && LibraryFolderMatcher.OtherIdTag(folder) is { } otherId)
                {
                    (series.TmdbId, series.MatchProblem) = await FindByIdAsync(otherId, cancellationToken);
                    continue;
                }

                var results = await provider.SearchShowsAsync(series.Title, series.Year, cancellationToken);
                (series.TmdbId, series.MatchProblem) = Decide(series.Title, series.Year,
                    [.. results.Select(r => new MatchCandidate(r.Id, r.Name, r.Year, r.OriginalName))]);
            }

            foreach (var movie in await db.Movies.Where(m => m.TmdbId == null && m.MatchProblem == null).ToListAsync(cancellationToken))
            {
                var results = await provider.SearchMoviesAsync(movie.Title, movie.Year, cancellationToken);
                (movie.TmdbId, movie.MatchProblem) = Decide(movie.Title, movie.Year,
                    [.. results.Select(r => new MatchCandidate(r.Id, r.Title, r.Year, r.OriginalTitle))]);
            }

            // Title, year and poster of matched movies, once (folders with a tag are never searched).
            foreach (var movie in await db.Movies.Where(m => m.TmdbId != null && m.RefreshedAt == null).ToListAsync(cancellationToken))
            {
                var details = await provider.GetMovieAsync(movie.TmdbId!.Value, cancellationToken);
                movie.Title = details.Title;
                movie.Year = details.Year ?? movie.Year;
                movie.PosterUrl = details.PosterUrl?.ToString();
                movie.RefreshedAt = DateTime.UtcNow;
            }
        }
        finally
        {
            // Keep the folders matched so far when TMDB stops answering halfway.
            await db.SaveChangesAsync(CancellationToken.None);
        }
    }

    /// <summary>Starts the problem of a folder tagged for a show TMDB doesn't have; such folders are looked up again at each scan.</summary>
    private const string NotOnTmdbYet = "Not on TMDB yet.";

    /// <summary>
    /// A folder the desktop app tagged [tvdbid-…] or [imdbid-…] because TMDB didn't have the show: TMDB may list it by now.
    /// </summary>
    private async Task<(int? Id, string? Problem)> FindByIdAsync(FolderId otherId, CancellationToken cancellationToken)
    {
        var tvdb = otherId.Kind == "tvdbid" && int.TryParse(otherId.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : (int?)null;
        var imdb = otherId.Kind == "imdbid" ? otherId.Value : null;
        return await provider.FindShowByIdAsync(imdb, tvdb, cancellationToken) is { } show
            ? (show.Id, null)
            : (null, $"{NotOnTmdbYet} The folder is tagged {otherId.Tag}, but the tracker follows shows by their TMDB id. "
                + "It looks again at each scan.");
    }

    private static (int? Id, string? Problem) Decide(string title, int? year, IReadOnlyList<MatchCandidate> candidates) =>
        MatchPicker.Pick(title, year, candidates) switch
        {
            null => (null, "Not found on TMDB. Add [tmdbid-…] with the right id to the folder name."),
            { IsSure: true } pick => (pick.Candidate.Id, null),
            var pick => (null, $"Not sure it is {pick.Candidate.Name}{(pick.Candidate.Year is { } y ? $" ({y})" : "")}. "
                + $"If it is, add [tmdbid-{pick.Candidate.Id}] to the folder name."),
        };
}
