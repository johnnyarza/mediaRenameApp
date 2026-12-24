using MediaRenamer.Core.Matching;

namespace MediaRenamer.Core.Metadata;

/// <summary>
/// A source asked only when TMDB finds nothing: its other titles and ids lead back to the TMDB entry.
/// Every call can throw <see cref="MetadataException"/>.
/// </summary>
public interface IOtherSource
{
    /// <summary>Name shown to the user, such as "TVmaze".</summary>
    string Name { get; }

    /// <summary>True for a source that knows anime best (AniList): asked first for anime.</summary>
    bool IsForAnime { get; }

    /// <summary>Listings whose name matches <paramref name="title"/>, best match first. Empty for a kind the source doesn't list.</summary>
    Task<IReadOnlyList<OtherListing>> SearchAsync(string title, MatchKind kind, CancellationToken cancellationToken = default);
}
