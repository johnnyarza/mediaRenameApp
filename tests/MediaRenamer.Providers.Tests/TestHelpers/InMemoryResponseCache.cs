using MediaRenamer.Providers.Caching;

namespace MediaRenamer.Providers.Tests.TestHelpers;

/// <summary>A cache that lives in memory and never expires.</summary>
internal sealed class InMemoryResponseCache : IResponseCache
{
    public Dictionary<string, string> Entries { get; } = [];

    public Task<string?> GetAsync(string key, CancellationToken cancellationToken = default) =>
        Task.FromResult(Entries.GetValueOrDefault(key));

    public Task SetAsync(string key, string content, CancellationToken cancellationToken = default)
    {
        Entries[key] = content;
        return Task.CompletedTask;
    }
}
