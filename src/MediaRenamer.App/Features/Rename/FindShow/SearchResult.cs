using MediaRenamer.Core.Matching;
using MediaRenamer.Core.Metadata;

namespace MediaRenamer.App.Features.Rename.FindShow;

/// <summary>One show or movie in the Find the show results.</summary>
/// <param name="Id">TMDB's id; for a result from another source, that source's id.</param>
public sealed record SearchResult(MatchKind Kind, int Id, string Name, int? Year, string? OriginalName, string? Overview, Uri? PosterUrl)
{
    public string NameWithYear => Year is { } year ? $"{Name} ({year})" : Name;

    /// <summary>"TMDB", or the other source the result comes from ("TVmaze", "AniList").</summary>
    public string Source { get; init; } = "TMDB";

    /// <summary>For a result from another source: its listing, which finds the show on TMDB once picked.</summary>
    public OtherListing? Listing { get; init; }

    /// <summary>"TV show · original name: 葬送のフリーレン"; for another source, its other names: "AniList · Sousou no Frieren".</summary>
    public string Details
    {
        get
        {
            var kind = Listing is not null ? Source : Kind == MatchKind.Show ? "TV show" : "Movie";
            return string.IsNullOrEmpty(OriginalName) || OriginalName == Name ? kind : $"{kind} · {OriginalName}";
        }
    }

    /// <summary>Set on the result the app would pick on its own.</summary>
    public bool IsBestMatch { get; init; }

    public static SearchResult From(ShowSummary show) =>
        new(MatchKind.Show, show.Id, show.Name, show.Year, show.OriginalName, show.Overview, show.PosterUrl);

    public static SearchResult From(MovieSummary movie) =>
        new(MatchKind.Movie, movie.Id, movie.Title, movie.Year, movie.OriginalTitle, movie.Overview, movie.PosterUrl);

    /// <summary>A listing from TVmaze or AniList; its other names (up to two) go in <see cref="OriginalName"/>.</summary>
    public static SearchResult From(OtherListing listing, string source, MatchKind kind) =>
        new(kind, listing.Id, listing.Titles[0], listing.Year, OtherNamesOf(listing), null, null) { Source = source, Listing = listing };

    public MovieSummary ToMovie() => new(Id, Name, Year, OriginalName, Overview, PosterUrl);

    private static string? OtherNamesOf(OtherListing listing) =>
        listing.Titles.Count > 1 ? string.Join(" · ", listing.Titles.Skip(1).Take(2)) : null;
}
