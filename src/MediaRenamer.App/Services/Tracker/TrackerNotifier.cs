using System.IO;
using MediaRenamer.Core.Renaming;
using MediaRenamer.Core.Settings;
using MediaRenamer.Core.Tracking;
using MediaRenamer.Providers.Tracker;

namespace MediaRenamer.App.Services.Tracker;

/// <summary>
/// Tells the tracker server when a batch renamed or moved files in a library folder, so Jellyfin rescans and the
/// watched state of the renamed episodes is kept. Does nothing without a tracker server; never blocks or fails the batch.
/// </summary>
public sealed class TrackerNotifier(SettingsService settings, TrackerConnectionStore store, TrackerClient client)
{
    public void BatchFinished(RenameJournal? journal)
    {
        if (journal is null || TrackerClient.ParseAddress(store.Address) is not { } address || store.AccessKey is not { } key)
        {
            return;
        }

        var library = settings.Current.Library;
        var roots = new[] { library.TvFolder, library.AnimeFolder, library.MovieFolder, library.MusicFolder }
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Select(r => Path.TrimEndingDirectorySeparator(Path.GetFullPath(r!)) + Path.DirectorySeparatorChar)
            .ToList();
        var touchesLibrary = journal.Entries
            .Where(e => e.State == EntryState.Done && !e.IsSidecar)
            .Any(e => roots.Any(r => e.SourcePath.StartsWith(r, StringComparison.OrdinalIgnoreCase)
                || e.TargetPath.StartsWith(r, StringComparison.OrdinalIgnoreCase)));
        if (!touchesLibrary)
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                await client.NotifyLibraryChangedAsync(address, key);
            }
            catch (TrackerException)
            {
                // The server is off or unreachable: its next scheduled scan catches up.
            }
        });
    }
}
