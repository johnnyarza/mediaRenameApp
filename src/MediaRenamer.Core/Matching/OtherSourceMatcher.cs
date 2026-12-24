using MediaRenamer.Core.Metadata;

namespace MediaRenamer.Core.Matching;

/// <summary>
/// Finds the TMDB entry for a title the plain TMDB search couldn't match. Shows: another source (TVmaze, AniList)
/// gives its ids and other titles, which lead back to TMDB; an AniList sequel TMDB keeps as a season of its first show is
/// found through the entries it continues (a <see cref="ShowPart"/>); when TMDB has nothing, TVmaze's own show is used. Movies: TMDB is searched again with other spellings
/// of the title, then with the other sources' titles.
/// </summary>
/// <remarks>
/// A listing counts only when one of its names is the file's title (as <see cref="TitleKey"/> sees it), and a TMDB result
/// only when its name is the one searched for, so a near miss is never taken for the show. A source that fails is skipped.
/// </remarks>
public sealed class OtherSourceMatcher(IMetadataProvider provider, IEnumerable<IOtherSource> sources)
{
    /// <summary>TMDB searches per listing, with its other titles.</summary>
    private const int MaxTitleSearches = 3;

    /// <summary>Entries walked back from a sequel to one TMDB has (Bleach's fourth Thousand-Year Blood War part is 4 back).</summary>
    private const int MaxPrequels = 6;

    private readonly IReadOnlyList<IOtherSource> _sources = [.. sources];

    /// <summary>The other sources, in the order given (TVmaze, AniList).</summary>
    public IReadOnlyList<IOtherSource> Sources => _sources;

    /// <param name="animeFirst">Ask the anime source first (the files look like anime).</param>
    /// <param name="outsideTmdb">
    /// TMDB had no result at all for the title: when no source leads back to TMDB, a show from an <see cref="IEpisodeSource"/>
    /// with a TheTVDB or IMDb id is returned instead (<see cref="FoundThrough{T}.OnTmdb"/> false), so the files can still be named.
    /// </param>
    public async Task<FoundThrough<ShowSummary>?> FindShowAsync(
        string title, int? year, bool animeFirst, bool outsideTmdb = false, CancellationToken cancellationToken = default)
    {
        FoundThrough<ShowSummary>? elsewhere = null;
        var ordered = animeFirst ? _sources.OrderByDescending(s => s.IsForAnime) : _sources.OrderBy(s => s.IsForAnime);
        foreach (var source in ordered)
        {
            foreach (var listing in await ListingsAsync(source, title, year, MatchKind.Show, cancellationToken))
            {
                if (await ShowOnTmdbAsync(listing, title, year, cancellationToken) is { } show)
                {
                    return new(show, source.Name);
                }

                if (await PartOnTmdbAsync(source, listing, cancellationToken) is { } part)
                {
                    return part;
                }

                if (outsideTmdb && elsewhere is null)
                {
                    elsewhere = Elsewhere(source, listing);
                }
            }
        }

        return elsewhere;
    }

    public async Task<FoundThrough<MovieSummary>?> FindMovieAsync(string title, int? year, CancellationToken cancellationToken = default)
    {
        // Without the year first: a file's year is often off by one, and that hides the movie from TMDB's search.
        foreach (var variant in TitleVariants.For(title))
        {
            var results = await provider.SearchMoviesAsync(variant, null, cancellationToken);
            if (OnlyMatch(results, r => [r.Title, r.OriginalTitle], r => r.Year, variant, year) is { } movie)
            {
                return new(movie, null);
            }
        }

        foreach (var source in _sources.OrderByDescending(s => s.IsForAnime))
        {
            foreach (var listing in await ListingsAsync(source, title, year, MatchKind.Movie, cancellationToken))
            {
                if (await MovieOnTmdbAsync(listing, title, year, cancellationToken) is { } movie)
                {
                    return new(movie, source.Name);
                }
            }
        }

        return null;
    }

    /// <summary>
    /// The TMDB show for a listing the user picked in Find the show, or the TMDB show it is a part of; else, from an <see cref="IEpisodeSource"/> with a
    /// TheTVDB or IMDb id, the source's own show (<see cref="FoundThrough{T}.OnTmdb"/> false). Null when neither works.
    /// </summary>
    public async Task<FoundThrough<ShowSummary>?> ResolveShowAsync(IOtherSource source, OtherListing listing, CancellationToken cancellationToken = default) =>
        await ShowOnTmdbAsync(listing, null, null, cancellationToken) is { } show
            ? new(show, source.Name)
            : await PartOnTmdbAsync(source, listing, cancellationToken) ?? Elsewhere(source, listing);

    /// <summary>The TMDB movie for a listing the user picked in Find the show, or null.</summary>
    public async Task<FoundThrough<MovieSummary>?> ResolveMovieAsync(IOtherSource source, OtherListing listing, CancellationToken cancellationToken = default) =>
        await MovieOnTmdbAsync(listing, null, null, cancellationToken) is { } movie ? new(movie, source.Name) : null;

    /// <summary>The listing's show on TMDB: by its TheTVDB or IMDb id, else by its other titles.</summary>
    /// <param name="searched">The title already searched on TMDB (left out of the searches); null when none was.</param>
    private async Task<ShowSummary?> ShowOnTmdbAsync(OtherListing listing, string? searched, int? year, CancellationToken cancellationToken)
    {
        if (HasIds(listing) && await provider.FindShowByIdAsync(listing.ImdbId, listing.TvdbId, cancellationToken) is { } byId)
        {
            return byId;
        }

        foreach (var name in OtherNames(listing, searched))
        {
            var results = await provider.SearchShowsAsync(name, null, cancellationToken);
            if (OnlyMatch(results, r => [r.Name, r.OriginalName], r => r.Year, name, listing.Year ?? year) is { } show)
            {
                return show;
            }
        }

        return null;
    }

    /// <summary>
    /// A sequel TMDB keeps as a season of the show: the entries it continues are walked back to one TMDB has, and the
    /// listing is placed in that show by the day it started. Null when the source doesn't link entries, or nothing fits.
    /// </summary>
    private async Task<FoundThrough<ShowSummary>?> PartOnTmdbAsync(IOtherSource source, OtherListing listing, CancellationToken cancellationToken)
    {
        if (source is not IPrequelSource prequels)
        {
            return null;
        }

        var current = listing;
        for (var hop = 0; hop < MaxPrequels; hop++)
        {
            OtherListing? before;
            try
            {
                before = await prequels.GetPrequelAsync(current.Id, cancellationToken);
            }
            catch (MetadataException)
            {
                return null;
            }

            if (before is null)
            {
                return null;
            }

            if (await ShowOnTmdbAsync(before, null, null, cancellationToken) is { } show)
            {
                var details = await provider.GetShowAsync(show.Id, cancellationToken);
                var part = await ShowParts.FindAsync(details, listing, source.Name, (n, ct) => provider.GetSeasonAsync(show.Id, n, ct), cancellationToken);
                return part is null ? null : new(show, source.Name) { Part = part };
            }

            current = before;
        }

        return null;
    }

    private async Task<MovieSummary?> MovieOnTmdbAsync(OtherListing listing, string? searched, int? year, CancellationToken cancellationToken)
    {
        foreach (var name in OtherNames(listing, searched))
        {
            var results = await provider.SearchMoviesAsync(name, null, cancellationToken);
            if (OnlyMatch(results, r => [r.Title, r.OriginalTitle], r => r.Year, name, listing.Year ?? year) is { } movie)
            {
                return movie;
            }
        }

        return null;
    }

    /// <summary>The source's own show, when the files can be named from it: it lists episodes and has an id Jellyfin reads.</summary>
    private static FoundThrough<ShowSummary>? Elsewhere(IOtherSource source, OtherListing listing) =>
        source is IEpisodeSource && HasIds(listing)
            ? new(new ShowSummary(listing.Id, listing.Titles[0], listing.Year, null, null, null), source.Name, OnTmdb: false)
            : null;

    private static bool HasIds(OtherListing listing) => listing.ImdbId is not null || listing.TvdbId is not null;

    /// <summary>
    /// The source's listing that carries the file's title, if it is the only one: with two ("Doctor Who" from 1963 and
    /// from 2005) the source can't tell which show the files are.
    /// </summary>
    private static async Task<IReadOnlyList<OtherListing>> ListingsAsync(IOtherSource source, string title, int? year, MatchKind kind, CancellationToken cancellationToken)
    {
        IReadOnlyList<OtherListing> listings;
        try
        {
            listings = await source.SearchAsync(title, kind, cancellationToken);
        }
        catch (MetadataException)
        {
            return [];
        }

        var key = TitleKey.Of(title);
        List<OtherListing> named = [.. listings.Where(l => key.Length > 0 && l.Titles.Any(t => TitleKey.Of(t) == key) && YearFits(l.Year, year))];
        return named.Count == 1 ? named : [];
    }

    /// <summary>The listing's names other than the one already searched, one per spelling.</summary>
    private static IEnumerable<string> OtherNames(OtherListing listing, string? searched)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal) { TitleKey.Of(searched) };
        return listing.Titles.Where(t => TitleKey.Of(t) is { Length: > 0 } key && seen.Add(key)).Take(MaxTitleSearches);
    }

    /// <summary>The one result named <paramref name="name"/> whose year fits; null when there is none or more than one.</summary>
    private static T? OnlyMatch<T>(IReadOnlyList<T> results, Func<T, string?[]> names, Func<T, int?> yearOf, string name, int? year)
        where T : class
    {
        var key = TitleKey.Of(name);
        var named = results.Where(r => key.Length > 0 && names(r).Any(n => TitleKey.Of(n) == key) && YearFits(yearOf(r), year)).ToList();
        if (named.Count > 1 && year is { } wanted)
        {
            named = [.. named.Where(r => yearOf(r) == wanted)];
        }

        return named.Count == 1 ? named[0] : null;
    }

    /// <summary>Years agree when either is unknown or they are at most one apart (a show listed from its first broadcast or its release).</summary>
    private static bool YearFits(int? a, int? b) => a is null || b is null || Math.Abs(a.Value - b.Value) <= 1;
}
