using MediaRenamer.Providers.Caching;
using MediaRenamer.Providers.Tests.TestHelpers;
using MediaRenamer.Providers.Tmdb;

namespace MediaRenamer.Providers.Tests.Tmdb;

/// <summary>
/// Checks against the real TMDB. Skipped unless TMDB_API_KEY is set (see <see cref="LiveTmdbFactAttribute"/>).
/// </summary>
public sealed class LiveTmdbTests : IDisposable
{
    private readonly TempDirectory _cacheFolder = new();
    private readonly TmdbClient _client;
    private readonly TmdbMetadataProvider _provider;

    public LiveTmdbTests()
    {
        var key = Environment.GetEnvironmentVariable(LiveTmdbFactAttribute.KeyVariable);
        _client = new TmdbClient(
            new HttpClient { BaseAddress = TmdbClient.DefaultBaseAddress, Timeout = TimeSpan.FromSeconds(20) },
            new FixedCredentials(key),
            new FileResponseCache(_cacheFolder.Path, TimeSpan.FromDays(7), TimeProvider.System));
        _provider = new TmdbMetadataProvider(_client);
    }

    [LiveTmdbFact]
    public async Task The_key_is_accepted()
    {
        await _client.TestKeyAsync(Environment.GetEnvironmentVariable(LiveTmdbFactAttribute.KeyVariable)!);
    }

    [LiveTmdbFact]
    public async Task Finds_a_show_and_its_episode_titles()
    {
        var results = await _provider.SearchShowsAsync("Severance", 2022);
        var show = Assert.Single(results, r => r.Id == 95396);

        var season = await _provider.GetSeasonAsync(show.Id, 1);

        Assert.Equal("Good News About Hell", season.Episodes[0].Title);
    }

    [LiveTmdbFact]
    public async Task Finds_a_movie()
    {
        var results = await _provider.SearchMoviesAsync("Inception", 2010);

        Assert.Contains(results, m => m.Id == 27205 && m.Year == 2010);
    }

    public void Dispose() => _cacheFolder.Dispose();
}
