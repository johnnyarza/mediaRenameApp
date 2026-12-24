using MediaRenamer.Core.Library;
using MediaRenamer.Core.Tracking;
using MediaRenamer.Providers.Tracker;

namespace MediaRenamer.App.Services.Tracker;

/// <summary>
/// Asks the tracker server which of the shows and movies about to be moved were added by hand there, for the Move
/// dialog's notes. Without a tracker server, or when it can't be reached in a few seconds, there are no notes.
/// </summary>
public sealed class HandAddedLookup(TrackerConnectionStore store, TrackerClient client)
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    public async Task<IReadOnlyList<string>> NotesAsync(IReadOnlyList<LibraryItem> items, CancellationToken cancellationToken = default)
    {
        items = [.. items.Where(i => i.Kind != LibraryKind.Music)]; // The tracker doesn't track music.
        if (items.Count == 0 || TrackerClient.ParseAddress(store.Address) is not { } address || store.AccessKey is not { } key)
        {
            return [];
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Patience);
        try
        {
            var wantsShows = items.Any(i => i.Kind != LibraryKind.Movies);
            var wantsMovies = items.Any(i => i.Kind == LibraryKind.Movies);
            var series = wantsShows ? client.GetSeriesAsync(address, key, timeout.Token) : Task.FromResult<IReadOnlyList<SeriesSummary>>([]);
            var movies = wantsMovies ? client.GetMoviesAsync(address, key, timeout.Token) : Task.FromResult<IReadOnlyList<MovieItem>>([]);
            return HandAddedNotes.For(items, await series, await movies);
        }
        catch (Exception ex) when (ex is TrackerException or OperationCanceledException)
        {
            return []; // The move works as before; the tracker joins the files at its next scan anyway.
        }
    }
}
