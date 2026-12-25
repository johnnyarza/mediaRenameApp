using MediaRenamer.Core.Tracking;
using MediaRenamer.Providers.Tracker;
using MediaRenamer.Tracker.Data;
using MediaRenamer.Tracker.Jellyfin;
using MediaRenamer.Tracker.Library;

namespace MediaRenamer.Tracker.Api;

/// <summary>Jellyfin sign-in, watched state, and "library changed" from the desktop app.</summary>
public static class JellyfinApi
{
    public static void MapJellyfinApi(this RouteGroupBuilder api)
    {
        api.MapGet("/jellyfin", GetStatusAsync);
        api.MapPost("/jellyfin", ConnectAsync);
        api.MapDelete("/jellyfin", async (JellyfinConnection connection, CancellationToken ct) =>
        {
            await connection.ClearAsync(ct);
            return Results.NoContent();
        });

        api.MapPost("/episodes/{id:int}/watched", async (int id, WatchedRequest request, TrackerDbContext db, WatchSync sync, CancellationToken ct) =>
            await db.Episodes.FindAsync([id], ct) is { } episode
                ? await SetWatchedAsync(sync, episode, request, ct)
                : Results.NotFound());
        api.MapPost("/movies/{id:int}/watched", async (int id, WatchedRequest request, TrackerDbContext db, WatchSync sync, CancellationToken ct) =>
            await db.Movies.FindAsync([id], ct) is { } movie
                ? await SetWatchedAsync(sync, movie, request, ct)
                : Results.NotFound());

        // The desktop app renamed or moved files in the library: let Jellyfin scan, then update and sync (restoring watched state).
        api.MapPost("/library/changed", (LibraryWorker worker) =>
        {
            worker.RequestScan(refreshJellyfinFirst: true);
            return Results.Accepted("/api/scan");
        });
    }

    private static async Task<JellyfinStatusResponse> GetStatusAsync(
        JellyfinConnection connection, JellyfinState state, JellyfinClient client, CancellationToken ct)
    {
        var (address, userName, isAdmin) = await connection.GetInfoAsync(ct);
        var connected = await connection.GetSessionAsync(ct) is not null;
        if (connected && state.Version is null && TrackerClient.ParseAddress(address) is { } uri)
        {
            state.SawVersion(await client.GetVersionAsync(uri, ct)); // Not read since the tracker started.
        }

        return new JellyfinStatusResponse(connected, address, userName, isAdmin, state.LastSync, state.LastError, state.Version);
    }

    private static async Task<IResult> ConnectAsync(
        JellyfinConnectRequest request,
        JellyfinClient client,
        JellyfinConnection connection,
        JellyfinState state,
        LibraryWorker worker,
        CancellationToken ct)
    {
        if (TrackerClient.ParseAddress(request.Address) is not { } address)
        {
            return Results.Problem("Enter Jellyfin's address, for example http://192.168.1.50:8096.", statusCode: StatusCodes.Status400BadRequest);
        }

        // Too old a Jellyfin lacks endpoints the sync needs: say so now rather than fail at every sync.
        var version = await client.GetVersionAsync(address, ct);
        if (version is not null && JellyfinSupport.IsTooOld(version))
        {
            return Results.Problem(JellyfinSupport.TooOldMessage(version), statusCode: StatusCodes.Status400BadRequest);
        }

        state.SawVersion(version);
        try
        {
            var (session, userName, isAdmin) = await client.SignInAsync(address, request.UserName.Trim(), request.Password, ct);
            await connection.SaveAsync(session, userName, isAdmin, ct);
        }
        catch (JellyfinException ex)
        {
            return Results.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }

        worker.RequestScan();
        return Results.Ok(await GetStatusAsync(connection, state, client, ct));
    }

    private static async Task<IResult> SetWatchedAsync(WatchSync sync, IWatchable item, WatchedRequest request, CancellationToken ct)
    {
        await sync.SetWatchedAsync(item, request.Watched, ct);
        return Results.NoContent();
    }
}
