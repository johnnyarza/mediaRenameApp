using System.Net;
using System.Net.Http.Json;
using MediaRenamer.Core.Tracking;
using MediaRenamer.Tracker.Api;
using Microsoft.AspNetCore.Mvc.Testing;

namespace MediaRenamer.Tracker.Tests.Api;

/// <summary>Runs the service in memory with its own database and library folders in a temp folder.</summary>
public sealed class TrackerApiTests : IDisposable
{
    private const string Key = "test-access-key";
    private readonly string _folder = Directory.CreateTempSubdirectory("tracker-tests-").FullName;
    private readonly WebApplicationFactory<Program> _factory;

    public TrackerApiTests()
    {
        var tv = Directory.CreateDirectory(Path.Combine(_folder, "TvShows")).FullName;
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(host => host
            .UseSetting("Tracker:AccessKey", Key)
            .UseSetting("Tracker:ScanIntervalHours", "0")
            .UseSetting("Tracker:DatabasePath", Path.Combine(_folder, "tracker.db"))
            .UseSetting("Tracker:TvFolder", tv)
            .UseSetting("Tracker:MovieFolder", Path.Combine(_folder, "not-mounted")));
    }

    [Fact]
    public async Task The_web_pages_ask_to_sign_in_first()
    {
        var response = await _factory.CreateClient().GetAsync("/series/1");
        var page = await response.Content.ReadAsStringAsync();

        Assert.Equal("/signin", response.RequestMessage!.RequestUri!.AbsolutePath);
        Assert.Contains("returnUrl=%2Fseries%2F1", response.RequestMessage.RequestUri.Query, StringComparison.Ordinal);
        Assert.Contains("isn&#x27;t connected to Jellyfin yet", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_home_screen_manifest_and_icons_are_served_without_signing_in()
    {
        // Browsers fetch the manifest without the sign-in cookie.
        var client = _factory.CreateClient();

        var manifest = await client.GetAsync("/manifest.webmanifest");
        var text = await manifest.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, manifest.StatusCode);
        Assert.Equal("application/manifest+json", manifest.Content.Headers.ContentType?.MediaType);
        Assert.Contains("\"display\": \"standalone\"", text, StringComparison.Ordinal);
        foreach (var icon in new[] { "icon-192.png", "icon-512.png", "maskable-512.png", "apple-touch-icon.png", "favicon-32.png" })
        {
            var response = await client.GetAsync($"/icons/{icon}");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("image/png", response.Content.Headers.ContentType?.MediaType);
        }
    }

    [Fact]
    public async Task Every_page_links_the_manifest_and_the_ios_icon()
    {
        var page = await _factory.CreateClient().GetStringAsync("/signin");

        Assert.Contains("rel=\"manifest\" href=\"manifest.webmanifest\"", page, StringComparison.Ordinal);
        Assert.Contains("rel=\"apple-touch-icon\" href=\"icons/apple-touch-icon.png\"", page, StringComparison.Ordinal);
        Assert.Contains("viewport-fit=cover", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Health_answers_without_a_key()
    {
        var response = await _factory.CreateClient().GetStringAsync("/health");

        Assert.Equal("ok", response);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("wrong-key")]
    public async Task The_api_refuses_a_missing_or_wrong_key(string? key)
    {
        var client = _factory.CreateClient();
        if (key is not null)
        {
            client.DefaultRequestHeaders.Add(AccessKeyFilter.HeaderName, key);
        }

        var response = await client.GetAsync("/api/status");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Status_lists_the_library_folders_and_whether_they_are_mounted()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add(AccessKeyFilter.HeaderName, Key);

        var status = await client.GetFromJsonAsync<StatusResponse>("/api/status");

        Assert.NotNull(status);
        Assert.Equal(TrackerApiLevel.Current, status.ApiLevel);
        Assert.False(status.TmdbConfigured);
        Assert.Collection(
            status.LibraryRoots,
            tv => Assert.Equal(("Tv", true), (tv.Kind, tv.Exists)),
            movies => Assert.Equal(("Movies", false), (movies.Kind, movies.Exists)));
    }

    [Fact]
    public async Task Rescan_finds_files_and_lists_what_needs_attention()
    {
        await File.WriteAllBytesAsync(Path.Combine(_folder, "TvShows", "loose S01E01.mkv"), [1]);
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add(AccessKeyFilter.HeaderName, Key);

        var started = await client.PostAsync("/api/scan", null);
        ScanStatusResponse? status = null;
        for (var i = 0; i < 100 && status?.LastFinished is null; i++)
        {
            await Task.Delay(50);
            status = await client.GetFromJsonAsync<ScanStatusResponse>("/api/scan");
        }

        Assert.Equal(HttpStatusCode.Accepted, started.StatusCode);
        Assert.Equal(1, status?.Files);
        Assert.Contains("No TMDB key", status?.LastError);
        var attention = await client.GetFromJsonAsync<List<AttentionItem>>("/api/attention");
        Assert.Equal("loose S01E01.mkv", Assert.Single(attention!).Path);
        Assert.Empty((await client.GetFromJsonAsync<List<SeriesSummary>>("/api/series"))!);
    }

    public void Dispose()
    {
        _factory.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); // Releases the database file so the folder can go.
        Directory.Delete(_folder, recursive: true);
    }
}
