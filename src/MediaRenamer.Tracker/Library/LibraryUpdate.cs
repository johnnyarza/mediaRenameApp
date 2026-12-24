using MediaRenamer.Core.Metadata;
using MediaRenamer.Tracker.Jellyfin;
using Microsoft.Extensions.Options;

namespace MediaRenamer.Tracker.Library;

/// <summary>
/// One full update: (optionally) let Jellyfin scan first, scan the folders, match new folders on TMDB, refresh shows that
/// are due, join shows and movies added by hand to their arrived files, link files to episodes, then sync the watched
/// state with Jellyfin.
/// </summary>
public sealed class LibraryUpdate(
    LibraryScanner scanner,
    TmdbMatcher matcher,
    SeriesRefresher refresher,
    EpisodeLinker linker,
    HandAddedJoiner joiner,
    JellyfinConnection jellyfin,
    JellyfinClient jellyfinClient,
    WatchSync watchSync,
    LibraryLock libraryLock,
    IOptions<TrackerOptions> options,
    ScanState state,
    TimeProvider time,
    ILogger<LibraryUpdate> logger)
{
    /// <param name="refreshJellyfinFirst">
    /// After the desktop app renamed or moved library files: Jellyfin scans first, so the sync sees its re-created items.
    /// </param>
    public async Task RunAsync(bool refreshJellyfinFirst, CancellationToken cancellationToken)
    {
        using var _ = await libraryLock.EnterAsync(cancellationToken);
        state.Started(time.GetUtcNow());
        int? files = null;
        int? refreshed = null;
        var problems = new List<string>();
        try
        {
            if (refreshJellyfinFirst && await jellyfin.GetSessionAsync(cancellationToken) is { } session)
            {
                await RefreshJellyfinAsync(session, problems, cancellationToken);
            }

            files = (await scanner.ScanAsync(cancellationToken)).Files;
            if (string.IsNullOrWhiteSpace(options.Value.TmdbApiKey))
            {
                problems.Add("No TMDB key on the server (Tracker__TmdbApiKey): files were scanned, episodes not fetched.");
            }
            else
            {
                await matcher.MatchAsync(cancellationToken);
                refreshed = await refresher.RefreshDueAsync(cancellationToken);
            }

            await joiner.JoinAsync(cancellationToken);
            await linker.LinkAsync(cancellationToken);
            await SyncWatchedAsync(problems, cancellationToken);
            logger.LogInformation("Library update done: {Files} files, {Refreshed} shows refreshed", files, refreshed);
        }
        catch (MetadataException ex)
        {
            // TMDB is down or the key is wrong: keep what was saved; the next run continues.
            problems.Add(ex.Message);
            logger.LogWarning(ex, "TMDB failed during the library update");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            problems.Add(ex.Message);
            logger.LogError(ex, "Library update failed");
        }
        finally
        {
            state.Finished(time.GetUtcNow(), files, refreshed, problems.Count == 0 ? null : string.Join(" ", problems));
        }
    }

    /// <summary>Only the watched-state sync (every few minutes, between library updates).</summary>
    public async Task SyncWatchedAsync(CancellationToken cancellationToken)
    {
        using var _ = await libraryLock.EnterAsync(cancellationToken);
        await SyncWatchedAsync([], cancellationToken);
    }

    private async Task SyncWatchedAsync(List<string> problems, CancellationToken cancellationToken)
    {
        try
        {
            if (await watchSync.SyncAsync(cancellationToken) is { } counts)
            {
                logger.LogInformation("Jellyfin sync: {Read} read, {Written} written, {Restored} restored", counts.Read, counts.Written, counts.Restored);
            }
        }
        catch (JellyfinException ex)
        {
            problems.Add(ex.Message);
            logger.LogWarning("Jellyfin sync failed: {Message}", ex.Message);
        }
    }

    private async Task RefreshJellyfinAsync(JellyfinSession session, List<string> problems, CancellationToken cancellationToken)
    {
        try
        {
            await jellyfinClient.RefreshLibraryAsync(session, TimeSpan.FromMinutes(15), cancellationToken);
        }
        catch (JellyfinException ex)
        {
            problems.Add(ex.Message);
            logger.LogWarning("Jellyfin library scan failed: {Message}", ex.Message);
        }
    }
}
