namespace MediaRenamer.Core.Metadata;

/// <summary>
/// A source that lists each season or part of an anime as its own entry (AniList) and knows which entry one continues.
/// Every call can throw <see cref="MetadataException"/>.
/// </summary>
public interface IPrequelSource
{
    /// <summary>The TV entry the listing continues ("Thousand-Year Blood War" continues "Bleach"); null for a first one.</summary>
    Task<OtherListing?> GetPrequelAsync(int id, CancellationToken cancellationToken = default);
}
