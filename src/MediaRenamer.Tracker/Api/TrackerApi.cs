using System.Reflection;
using MediaRenamer.Core.Tracking;
using MediaRenamer.Tracker.Data;
using MediaRenamer.Tracker.Library;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace MediaRenamer.Tracker.Api;

/// <summary>The service's HTTP endpoints.</summary>
public static class TrackerApi
{
    public static void MapTrackerApi(this WebApplication app)
    {
        // For Docker's health check: no key needed, says nothing about the library.
        app.MapGet("/health", () => Results.Text("ok"));

        var api = app.MapGroup("/api").AddEndpointFilter<AccessKeyFilter>();
        api.MapGet("/status", GetStatusAsync);
        api.MapJellyfinApi();

        api.MapGet("/series", (LibraryQueries q, CancellationToken ct) => q.SeriesAsync(ct));
        api.MapGet("/series/{id:int}", async Task<IResult> (int id, LibraryQueries q, CancellationToken ct) =>
            await q.SeriesDetailAsync(id, ct) is { } detail ? Results.Ok(detail) : Results.NotFound());
        api.MapGet("/missing", (LibraryQueries q, CancellationToken ct) => q.MissingAsync(ct));
        api.MapGet("/upcoming", (LibraryQueries q, CancellationToken ct, int? days) => q.UpcomingAsync(Math.Clamp(days ?? 30, 1, 365), ct));
        api.MapGet("/movies", (LibraryQueries q, CancellationToken ct) => q.MoviesAsync(ct));
        api.MapGet("/attention", (LibraryQueries q, CancellationToken ct) => q.AttentionAsync(ct));
        api.MapGet("/notifications", (LibraryQueries q, CancellationToken ct, int? after) => q.NotificationsAsync(after ?? 0, 50, ct));

        // Rescan: starts a library update in the background; poll GET /api/scan to see when it is done.
        api.MapGet("/scan", (ScanState state) => state.Status);
        api.MapPost("/scan", (LibraryWorker worker, ScanState state) =>
        {
            worker.RequestScan();
            return Results.Accepted("/api/scan", state.Status);
        });
    }

    private static async Task<StatusResponse> GetStatusAsync(TrackerDbContext db, IOptions<TrackerOptions> options, CancellationToken cancellationToken)
    {
        var roots = await db.LibraryRoots.AsNoTracking().ToListAsync(cancellationToken);
        return new StatusResponse(
            Version,
            !string.IsNullOrWhiteSpace(options.Value.TmdbApiKey),
            [.. roots.OrderBy(r => r.Kind).Select(r => new LibraryRootStatus(r.Kind.ToString(), r.Path, Directory.Exists(r.Path)))]);
    }

    private static string Version =>
        typeof(TrackerApi).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "0.0.0";
}
