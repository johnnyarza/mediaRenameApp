using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using MediaRenamer.Core.Tracking;
using MediaRenamer.Tracker.Api;
using MediaRenamer.Tracker.Jellyfin;
using MediaRenamer.Tracker.Tests.Library;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace MediaRenamer.Tracker.Tests.Web;

/// <summary>The web pages in the running service: sign in with the form, then the library.</summary>
public sealed partial class WebPagesTests : IDisposable
{
    private const string Key = "test-access-key";
    private readonly string _folder = Directory.CreateTempSubdirectory("tracker-web-tests-").FullName;
    private readonly FakeJellyfin _jellyfin = new();
    private readonly WebApplicationFactory<Program> _factory;

    public WebPagesTests()
    {
        var tv = Directory.CreateDirectory(Path.Combine(_folder, "TvShows")).FullName;
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(host => host
            .UseSetting("Tracker:AccessKey", Key)
            .UseSetting("Tracker:ScanIntervalHours", "0")
            .UseSetting("Tracker:DatabasePath", Path.Combine(_folder, "tracker.db"))
            .UseSetting("Tracker:TvFolder", tv)
            .ConfigureTestServices(services => services.AddSingleton(new JellyfinClient(new HttpClient(_jellyfin, disposeHandler: false)))));
    }

    [Fact]
    public async Task Connecting_says_jellyfin_s_version_and_refuses_one_too_old()
    {
        var api = _factory.CreateClient();
        api.DefaultRequestHeaders.Add(AccessKeyFilter.HeaderName, Key);
        var request = new JellyfinConnectRequest(FakeJellyfin.Address.ToString(), "viewer", "pw");

        _jellyfin.Version = "10.8.13";
        var old = await api.PostAsJsonAsync("/api/jellyfin", request);
        Assert.Equal(HttpStatusCode.BadRequest, old.StatusCode);
        Assert.Contains("needs Jellyfin 10.9 or newer", await old.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        _jellyfin.Version = "12.4.0";
        var connected = await api.PostAsJsonAsync("/api/jellyfin", request);
        connected.EnsureSuccessStatusCode();
        Assert.Equal("12.4.0", (await connected.Content.ReadFromJsonAsync<JellyfinStatusResponse>())!.Version);
    }

    [Fact]
    public async Task Signing_in_with_the_connected_jellyfin_user_opens_the_library()
    {
        var api = _factory.CreateClient();
        api.DefaultRequestHeaders.Add(AccessKeyFilter.HeaderName, Key);
        (await api.PostAsJsonAsync("/api/jellyfin", new JellyfinConnectRequest(FakeJellyfin.Address.ToString(), "viewer", "pw"))).EnsureSuccessStatusCode();
        var browser = _factory.CreateClient();

        var wrong = await SubmitSignInAsync(browser, "viewer", "nope");
        Assert.Contains("didn&#x27;t accept this user name and password", wrong, StringComparison.Ordinal);

        var library = await SubmitSignInAsync(browser, "viewer", "pw");
        Assert.Contains("<h1>Library</h1>", library, StringComparison.Ordinal);
        Assert.Contains("Signed in as viewer", library, StringComparison.Ordinal);

        Assert.Contains("<h1>Upcoming</h1>", await browser.GetStringAsync("/upcoming?days=7"), StringComparison.Ordinal);
        var calendar = await browser.GetStringAsync("/upcoming?view=calendar&month=2026-12");
        Assert.Contains("role=\"grid\" aria-label=\"December 2026\"", calendar, StringComparison.Ordinal);
        Assert.Contains("<h1>Missing</h1>", await browser.GetStringAsync("/missing"), StringComparison.Ordinal);
        Assert.Contains("<h1>Tracker settings</h1>", await browser.GetStringAsync("/settings"), StringComparison.Ordinal);
        Assert.DoesNotContain("class=\"in-app\"", library, StringComparison.Ordinal);

        // Inside the desktop app, the pages put their navigation in tabs (the app has its own side navigation).
        using var inApp = new HttpRequestMessage(HttpMethod.Get, "/upcoming");
        inApp.Headers.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 Edg/140.0 MediaRenamerApp");
        var page = await (await browser.SendAsync(inApp)).Content.ReadAsStringAsync();
        Assert.Contains("<body class=\"in-app\">", page, StringComparison.Ordinal);
    }

    private static async Task<string> SubmitSignInAsync(HttpClient browser, string userName, string password)
    {
        var form = await browser.GetStringAsync("/signin?returnUrl=%2F");
        var token = AntiforgeryToken().Match(form).Groups[1].Value;
        var response = await browser.PostAsync("/signin?returnUrl=%2F", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["_handler"] = "signin",
            ["__RequestVerificationToken"] = token,
            ["Input.UserName"] = userName,
            ["Input.Password"] = password,
        }));
        return await response.Content.ReadAsStringAsync();
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();

    public void Dispose()
    {
        _factory.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(_folder, recursive: true);
    }
}
