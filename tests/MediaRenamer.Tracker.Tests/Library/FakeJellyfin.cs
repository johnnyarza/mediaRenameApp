using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;

namespace MediaRenamer.Tracker.Tests.Library;

/// <summary>Jellyfin stand-in answering the calls JellyfinClient makes, with items kept in memory.</summary>
internal sealed partial class FakeJellyfin : HttpMessageHandler
{
    public const string UserId = "user1";

    public static readonly Uri Address = new("http://jellyfin.test:8096/");

    public List<Item> Items { get; } = [];

    public bool IsDown { get; set; }

    /// <summary>What System/Info/Public reports.</summary>
    public string Version { get; set; } = "12.4.0";

    public int LibraryRefreshes { get; private set; }

    /// <summary>User name → id and password. "viewer" is the one the tracker connects as.</summary>
    public Dictionary<string, (string Id, string Password)> Users { get; } = new()
    {
        ["viewer"] = (UserId, "pw"),
        ["guest"] = ("user2", "guest-pw"),
    };

    public int WebLogouts { get; private set; }

    public Item AddSeries(string id, int? tmdb, string? path = null) => Add(new Item(id, "Series", null, null, null, tmdb) { Path = path });

    public Item AddEpisode(string id, string seriesId, int season, int episode) => Add(new Item(id, "Episode", seriesId, season, episode, null));

    public Item AddMovie(string id, int? tmdb, string? path = null) => Add(new Item(id, "Movie", null, null, null, tmdb) { Path = path });

    public Item Get(string id) => Items.Single(i => i.Id == id);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (IsDown)
        {
            throw new HttpRequestException("Connection refused");
        }

        var path = request.RequestUri!.AbsolutePath.Trim('/');
        var query = request.RequestUri.Query;
        if (path == "System/Info/Public")
        {
            return Json(new { Version, ProductName = "Jellyfin Server" });
        }

        if (path == "Users/AuthenticateByName")
        {
            var body = await request.Content!.ReadFromJsonAsync<SignInBody>(cancellationToken);
            if (!Users.TryGetValue(body!.Username, out var user) || user.Password != body.Pw)
            {
                return new HttpResponseMessage(HttpStatusCode.Unauthorized);
            }

            // The web pages' sign-in comes from another device and gets its own token.
            var web = request.Headers.GetValues("Authorization").Single().Contains("media-renamer-tracker-web", StringComparison.Ordinal);
            return Json(new { User = new { Id = user.Id, Name = body.Username, Policy = new { IsAdministrator = true } }, AccessToken = web ? "web-token" : "token1" });
        }

        if (path == "Sessions/Logout")
        {
            WebLogouts += request.Headers.GetValues("Authorization").Single().Contains("Token=\"web-token\"", StringComparison.Ordinal) ? 1 : 0;
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        }

        if (!(request.Headers.TryGetValues("Authorization", out var auth) && auth.Single().Contains("Token=\"token1\"", StringComparison.Ordinal)))
        {
            return new HttpResponseMessage(HttpStatusCode.Unauthorized);
        }

        switch (path)
        {
            case "Items":
                var type = TypeParameter().Match(query).Groups[1].Value;
                return Json(new { Items = Items.Where(i => i.Type == type).Select(i => i.ToDto()) });
            case "Library/Refresh":
                LibraryRefreshes++;
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            case "ScheduledTasks":
                return Json(new[] { new { Key = "RefreshLibrary", State = "Idle" } });
        }

        if (PlayedRoute().Match(path) is { Success: true } played)
        {
            if (Items.SingleOrDefault(i => i.Id == played.Groups[1].Value) is not { } item)
            {
                return new HttpResponseMessage(HttpStatusCode.NotFound);
            }

            item.Played = request.Method == HttpMethod.Post;
            return new HttpResponseMessage(HttpStatusCode.OK);
        }

        if (UserDataRoute().Match(path) is { Success: true } userData)
        {
            var body = await request.Content!.ReadFromJsonAsync<UserDataBody>(cancellationToken);
            var item = Get(userData.Groups[1].Value);
            item.Played = body!.Played;
            item.PositionTicks = body.PlaybackPositionTicks;
            return new HttpResponseMessage(HttpStatusCode.OK);
        }

        return new HttpResponseMessage(HttpStatusCode.NotFound);
    }

    private Item Add(Item item)
    {
        Items.Add(item);
        return item;
    }

    private static HttpResponseMessage Json(object value) => new(HttpStatusCode.OK) { Content = JsonContent.Create(value) };

    private sealed record SignInBody(string Username, string Pw);

    [GeneratedRegex(@"IncludeItemTypes=(\w+)")]
    private static partial Regex TypeParameter();

    [GeneratedRegex(@"^UserPlayedItems/([^/]+)$")]
    private static partial Regex PlayedRoute();

    [GeneratedRegex(@"^UserItems/([^/]+)/UserData$")]
    private static partial Regex UserDataRoute();

    private sealed record UserDataBody(bool Played, long PlaybackPositionTicks);

    internal sealed class Item(string id, string type, string? seriesId, int? season, int? episode, int? tmdb)
    {
        public string Id { get; } = id;

        public string Type { get; } = type;

        public bool Played { get; set; }

        public long PositionTicks { get; set; }

        public string? Path { get; init; }

        public object ToDto() => new
        {
            Id,
            SeriesId = seriesId,
            Path,
            ParentIndexNumber = season,
            IndexNumber = episode,
            ProviderIds = tmdb is { } t ? new Dictionary<string, string> { ["Tmdb"] = t.ToString(System.Globalization.CultureInfo.InvariantCulture) } : null,
            UserData = new { Played, PlaybackPositionTicks = PositionTicks, LastPlayedDate = Played ? new DateTime(2026, 12, 20, 0, 0, 0, DateTimeKind.Utc) : (DateTime?)null },
        };
    }
}
