using System.Text.Json.Serialization;
using MediaRenamer.Core.Matching;
using MediaRenamer.Core.Metadata;
using MediaRenamer.Providers.AniList;
using MediaRenamer.Providers.Caching;
using MediaRenamer.Providers.Tmdb;
using MediaRenamer.Providers.TvMaze;
using MediaRenamer.Tracker;
using MediaRenamer.Tracker.Api;
using MediaRenamer.Tracker.Components;
using MediaRenamer.Tracker.Data;
using MediaRenamer.Tracker.Jellyfin;
using MediaRenamer.Tracker.Library;
using MediaRenamer.Tracker.Notifications;
using MediaRenamer.Tracker.Web;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var options = builder.Configuration.GetSection(TrackerOptions.Section).Get<TrackerOptions>() ?? new TrackerOptions();
if (string.IsNullOrWhiteSpace(options.AccessKey))
{
    throw new InvalidOperationException(
        "Set an access key: the environment variable Tracker__AccessKey (in docker-compose.yml) or Tracker:AccessKey in appsettings.json.");
}

builder.Services.Configure<TrackerOptions>(builder.Configuration.GetSection(TrackerOptions.Section));
builder.Services.AddDbContext<TrackerDbContext>(db => db.UseSqlite($"Data Source={options.DatabasePath}"));
builder.Services.AddProblemDetails();
builder.Services.ConfigureHttpJsonOptions(json => json.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// TMDB without a response cache: the database keeps what is needed, RefreshPolicy decides when to ask again.
builder.Services.AddSingleton<ITmdbCredentials, ServerTmdbCredentials>();
builder.Services.AddSingleton(sp => new TmdbClient(
    new HttpClient(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(15) })
    {
        BaseAddress = TmdbClient.DefaultBaseAddress,
        Timeout = TimeSpan.FromSeconds(30),
    },
    sp.GetRequiredService<ITmdbCredentials>(),
    new NoResponseCache()));
builder.Services.AddSingleton<IMetadataProvider, TmdbMetadataProvider>();

// TVmaze and AniList, searched from the Add panel; a pick is added through its TMDB entry.
builder.Services.AddSingleton<IOtherSource>(_ => new TvMazeClient(SourceHttpClient(TvMazeClient.DefaultBaseAddress), new NoResponseCache(), TimeProvider.System));
builder.Services.AddSingleton<IOtherSource>(_ => new AniListClient(SourceHttpClient(null), new NoResponseCache(), TimeProvider.System));
builder.Services.AddSingleton<OtherSourceMatcher>();

// Library scans: in the background at start and every few hours, or on POST /api/scan.
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<ScanState>();
builder.Services.AddSingleton<LibraryLock>();
builder.Services.AddScoped<LibraryScanner>();
builder.Services.AddScoped<TmdbMatcher>();
builder.Services.AddScoped<SeriesRefresher>();
builder.Services.AddScoped<EpisodeLinker>();
builder.Services.AddScoped<HandAddedJoiner>();
builder.Services.AddScoped<LibraryUpdate>();

// Jellyfin: the sign-in token is encrypted with data protection keys kept next to the database (on the /data volume).
builder.Services.AddDataProtection()
    .SetApplicationName("MediaRenamer.Tracker")
    .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(options.DatabasePath))!, "keys")));
builder.Services.AddSingleton(new JellyfinClient(new HttpClient { Timeout = TimeSpan.FromSeconds(60) }));
builder.Services.AddSingleton<JellyfinState>();
builder.Services.AddScoped<JellyfinConnection>();
builder.Services.AddScoped<WatchSync>();
builder.Services.AddScoped<LibraryQueries>();
builder.Services.AddScoped<LibraryEdits>();
builder.Services.AddSingleton<TrackerSchedule>();
builder.Services.AddSingleton<LibraryWorker>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<LibraryWorker>());
builder.Services.AddSingleton(new NtfyClient(new HttpClient { Timeout = TimeSpan.FromSeconds(15) }));
builder.Services.AddScoped<NtfySettingsStore>();
builder.Services.AddScoped<NotificationPlanner>();
builder.Services.AddScoped<NotificationRunner>();
builder.Services.AddHostedService<NotificationWorker>();

// The web pages (Blazor Server), signed in with the Jellyfin user. The API keeps the access key.
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddWebAuth();
builder.Services.AddScoped<ToastService>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<TrackerDbContext>();
    await DatabaseSetup.PrepareAsync(db, options);
    await app.Services.GetRequiredService<TrackerSchedule>().LoadAsync(db);
}

// Behind Caddy (HTTPS on the NAS, deploy/caddy): take the browser's scheme and address from the proxy's headers, so the
// sign-in cookie is marked secure. Caddy reaches the service over Docker's own network, whose addresses vary, so any
// proxy is trusted; the service is only reachable at home or over the VPN.
var forwarded = new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto };
forwarded.KnownIPNetworks.Clear();
forwarded.KnownProxies.Clear();
app.UseForwardedHeaders(forwarded);

app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapTrackerApi();
app.MapWebAuth();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
await app.RunAsync();

// An HttpClient for TVmaze or AniList: a short timeout, as a search waits on it.
static HttpClient SourceHttpClient(Uri? baseAddress) =>
    new(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(15) })
    {
        BaseAddress = baseAddress,
        Timeout = TimeSpan.FromSeconds(10),
    };

/// <summary>Visible to the tests (WebApplicationFactory).</summary>
public partial class Program;
