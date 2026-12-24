namespace MediaRenamer.Providers.Caching;

/// <summary>
/// Keeps provider responses so the same request isn't sent again (TMDB asks clients to cache).
/// Best effort: a cache that can't be read or written behaves as if it were empty.
/// </summary>
public interface IResponseCache
{
    /// <summary>The saved response for <paramref name="key"/>, or null when there is none or it is too old.</summary>
    Task<string?> GetAsync(string key, CancellationToken cancellationToken = default);

    Task SetAsync(string key, string content, CancellationToken cancellationToken = default);
}
