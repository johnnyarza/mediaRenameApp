using System.Globalization;
using MediaRenamer.Core.Matching;
using MediaRenamer.Core.Metadata;
using MediaRenamer.Core.Music;

namespace MediaRenamer.App.Features.Rename;

/// <summary>The web page of a match, opened from its poster: TMDB, TVmaze or MusicBrainz.</summary>
/// <param name="Site">"TMDB", for the tooltip.</param>
public sealed record MatchPage(Uri Url, string Site)
{
    /// <summary>
    /// A TMDB show (the season, for a part of one found through AniList) or movie, a TVmaze show, or a MusicBrainz release.
    /// Null for an album named from its tags.
    /// </summary>
    public static MatchPage? For(ShowDetails? show, ShowPart? part, MovieSummary? movie, AlbumRelease? release)
    {
        if (show is not null)
        {
            if (!show.IsOnTmdb)
            {
                return show.Source == "TVmaze" ? new(new Uri($"https://www.tvmaze.com/shows/{Id(show.Id)}"), "TVmaze") : null;
            }

            var season = part is null ? string.Empty : $"/season/{Id(part.Season)}";
            return new(new Uri($"https://www.themoviedb.org/tv/{Id(show.Id)}{season}"), "TMDB");
        }

        if (movie is not null)
        {
            return new(new Uri($"https://www.themoviedb.org/movie/{Id(movie.Id)}"), "TMDB");
        }

        return release is null ? null : new(new Uri($"https://musicbrainz.org/release/{Uri.EscapeDataString(release.Id)}"), "MusicBrainz");
    }

    private static string Id(int id) => id.ToString(CultureInfo.InvariantCulture);
}
