using MediaRenamer.Providers.Tmdb;

namespace MediaRenamer.Providers.Tests.TestHelpers;

/// <summary>Builds a <see cref="TmdbClient"/> wired to a <see cref="StubHttpHandler"/>, with no retry delays.</summary>
internal static class TmdbTestClient
{
    public const string ApiKey = "0123456789abcdef0123456789abcdef";

    public static TmdbClient Create(StubHttpHandler handler, string? key = ApiKey, InMemoryResponseCache? cache = null) =>
        new(new HttpClient(handler) { BaseAddress = TmdbClient.DefaultBaseAddress },
            new FixedCredentials(key),
            cache ?? new InMemoryResponseCache(),
            new TmdbClientOptions { RetryDelay = TimeSpan.Zero });
}
