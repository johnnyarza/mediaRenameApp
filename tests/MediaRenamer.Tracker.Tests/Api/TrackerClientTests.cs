using MediaRenamer.Core.Tracking;
using MediaRenamer.Providers.Tracker;
using Microsoft.AspNetCore.Mvc.Testing;

namespace MediaRenamer.Tracker.Tests.Api;

/// <summary>The desktop app's client against the real service, run in memory.</summary>
public sealed class TrackerClientTests : IDisposable
{
    private const string Key = "test-access-key";
    private readonly string _folder = Directory.CreateTempSubdirectory("tracker-client-tests-").FullName;
    private readonly WebApplicationFactory<Program> _factory;

    public TrackerClientTests()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(host => host
            .UseSetting("Tracker:AccessKey", Key)
            .UseSetting("Tracker:ScanIntervalHours", "0")
            .UseSetting("Tracker:DatabasePath", Path.Combine(_folder, "tracker.db"))
            .UseSetting("Tracker:TmdbApiKey", "tmdb")
            .UseSetting("Tracker:AnimeFolder", _folder));
    }

    [Fact]
    public async Task Gets_the_status_with_the_right_key()
    {
        var http = _factory.CreateClient();

        var status = await new TrackerClient(http).GetStatusAsync(http.BaseAddress!, Key);

        Assert.True(status.TmdbConfigured);
        var root = Assert.Single(status.LibraryRoots);
        Assert.Equal(("Anime", true), (root.Kind, root.Exists));
    }

    [Fact]
    public async Task Reads_the_tracked_shows_and_movies()
    {
        var http = _factory.CreateClient();
        var client = new TrackerClient(http);

        Assert.Empty(await client.GetSeriesAsync(http.BaseAddress!, Key));
        Assert.Empty(await client.GetMoviesAsync(http.BaseAddress!, Key));
        Assert.Empty(await client.GetNotificationsAsync(http.BaseAddress!, Key, after: 0));
    }

    [Fact]
    public async Task A_wrong_key_is_reported_as_such()
    {
        var http = _factory.CreateClient();

        var ex = await Assert.ThrowsAsync<TrackerException>(() => new TrackerClient(http).GetStatusAsync(http.BaseAddress!, "nope"));

        Assert.Equal(TrackerErrorKind.WrongAccessKey, ex.Kind);
    }

    [Fact]
    public async Task A_page_that_is_not_the_tracker_is_reported_as_unreachable()
    {
        var http = _factory.CreateClient();

        var ex = await Assert.ThrowsAsync<TrackerException>(
            () => new TrackerClient(http).GetStatusAsync(new Uri(http.BaseAddress!, "nothing-here/"), Key));

        Assert.Equal(TrackerErrorKind.Unreachable, ex.Kind);
    }

    [Theory]
    [InlineData("192.168.1.50:8085", "http://192.168.1.50:8085/")]
    [InlineData(" http://nas:8085/ ", "http://nas:8085/")]
    [InlineData("https://tracker.example.com", "https://tracker.example.com/")]
    [InlineData("http://nas/tracker", "http://nas/tracker/")]
    public void Parses_what_the_user_typed(string typed, string expected)
    {
        Assert.Equal(expected, TrackerClient.ParseAddress(typed)?.ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ftp://nas")]
    [InlineData("http://nas?x=1")]
    public void Rejects_what_is_not_a_web_address(string typed)
    {
        Assert.Null(TrackerClient.ParseAddress(typed));
    }

    public void Dispose()
    {
        _factory.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(_folder, recursive: true);
    }
}
