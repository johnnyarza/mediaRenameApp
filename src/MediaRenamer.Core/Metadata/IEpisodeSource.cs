namespace MediaRenamer.Core.Metadata;

/// <summary>
/// An <see cref="IOtherSource"/> that also lists episodes (TVmaze), so a show TMDB doesn't have can still be named.
/// Its shows carry <see cref="ShowDetails.OtherFolderId"/>. Every call can throw <see cref="MetadataException"/>.
/// </summary>
public interface IEpisodeSource : IOtherSource
{
    /// <param name="showId">The source's own id, from <see cref="OtherListing.Id"/>.</param>
    Task<ShowDetails> GetShowAsync(int showId, CancellationToken cancellationToken = default);

    /// <summary>One season with its episodes; specials are left out.</summary>
    Task<SeasonDetails> GetSeasonAsync(int showId, int seasonNumber, CancellationToken cancellationToken = default);
}
