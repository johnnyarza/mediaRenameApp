namespace MediaRenamer.Providers.Caching;

/// <summary>Keeps nothing: for the tracker, which stores what it needs in its database and decides itself when to ask again.</summary>
public sealed class NoResponseCache : IResponseCache
{
    public Task<string?> GetAsync(string key, CancellationToken cancellationToken = default) => Task.FromResult<string?>(null);

    public Task SetAsync(string key, string content, CancellationToken cancellationToken = default) => Task.CompletedTask;
}
