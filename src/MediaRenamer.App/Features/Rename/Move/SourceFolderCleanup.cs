using System.IO;
using System.Windows;
using MediaRenamer.App.Services.Tracker;
using MediaRenamer.Core.Files;
using MediaRenamer.Core.Library;
using MediaRenamer.Core.Renaming;
using MediaRenamer.Core.Settings;
using MediaRenamer.Core.Tracking;
using MediaRenamer.Providers.Tracker;
using Microsoft.Extensions.Logging;

namespace MediaRenamer.App.Features.Rename.Move;

/// <summary>
/// "Delete the source folder if it ends up empty", after a move and again from "Try again": removes the folders, sets
/// leftovers aside in the batch, and keeps the folders left (and why) in the journal for the result summary and History.
/// <para>
/// Then a second look: Jellyfin, saving its metadata as .nfo, writes them again for the moved show at its old path while
/// it rescans, and so creates the removed folder again. Once the tracker says the rescan is done (without a tracker: after
/// 2 and 10 minutes), a removed folder that is back is removed again, if it holds only leftovers. Never one with a media
/// file in it (<see cref="MediaFileTypes"/> and the video types from Settings), and never after the batch was undone.
/// </para>
/// </summary>
public sealed class SourceFolderCleanup(
    RenameEngine engine,
    SettingsService settings,
    JournalStore store,
    TrackerConnectionStore tracker,
    TrackerClient trackerClient,
    ILogger<SourceFolderCleanup> logger)
{
    private static readonly TimeSpan TrackerPoll = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan TrackerPatience = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan[] WithoutTracker = [TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(8)];

    /// <summary>A batch's folders were removed again by the second look; on the UI thread.</summary>
    public event Action<RenameJournal>? Rechecked;

    /// <summary>The second look found removed folders back that it couldn't remove again (listed); on the UI thread.</summary>
    public event Action<RenameJournal, IReadOnlyList<LeftFolder>>? CameBack;

    /// <summary>A clean-up changed the folders left of a batch (after a move, Try again, the second look).</summary>
    public event Action? Changed;

    /// <summary>Cleans the folders the moved files came from, then looks again later (see the class).</summary>
    /// <param name="libraryRoots">The library folders of the move: never removed.</param>
    public async Task RunAsync(RenameJournal journal, IEnumerable<string> libraryRoots)
    {
        var roots = libraryRoots.Where(r => r.Length > 0).ToList();
        var movedAt = DateTimeOffset.Now;
        var cleanup = await RunAsync(journal, [.. LibraryItems.SourceFolders(journal)], roots, onUiThread: false);
        if (cleanup.Deleted.Count > 0)
        {
            _ = LookAgainLaterAsync(journal, cleanup.Deleted, roots, movedAt);
        }
    }

    /// <summary>
    /// After an undo: removes the show and season folders <paramref name="original"/> created, when only leftovers
    /// (Jellyfin's .nfo and pictures, written after the move) are in them. Leftovers are set aside in the undo batch.
    /// Folders still holding anything else stay, and are not listed as left.
    /// </summary>
    public Task RemoveCreatedFoldersAsync(RenameJournal original, RenameJournal undo) =>
        original.CreatedFolders.Count == 0
            ? Task.CompletedTask
            : RunAsync(
                undo,
                [.. original.CreatedFolders],
                LibraryItems.RootsFrom(settings.Current.Library).Values.OfType<string>().Where(r => r.Length > 0).ToList(),
                onUiThread: false,
                recordLeft: false);

    /// <summary>Checks the folders left last time again, with the library folders from Settings.</summary>
    public Task RetryAsync(RenameJournal journal) =>
        RunAsync(
            journal,
            [.. journal.FoldersLeft.Select(f => f.Folder)],
            LibraryItems.RootsFrom(settings.Current.Library).Values.OfType<string>().Where(r => r.Length > 0).ToList(),
            onUiThread: false);

    private async Task<FolderCleanup> RunAsync(
        RenameJournal journal, IReadOnlyList<string> folders, IReadOnlyList<string> roots, bool onUiThread, bool recordLeft = true, bool cameBack = false)
    {
        // The watched download folders stay too, even when the last download in one was moved out.
        var protectedFolders = roots.Concat(EmptyFolderCleaner.UserFolders()).Concat(settings.Current.Watch.Folders).ToList();
        var leftovers = ExtensionList.Parse(settings.Current.Library.LeftoverExtensions);
        var videos = ExtensionList.Parse(settings.Current.Files.VideoExtensions);

        // The second look runs while the result summary may be showing the batch: changes to the journal are made on the
        // UI thread, so the screen never reads it half-changed.
        void OnUi(Action action)
        {
            if (onUiThread && Application.Current?.Dispatcher is { } dispatcher)
            {
                dispatcher.Invoke(action);
            }
            else
            {
                action();
            }
        }

        // Leftover .nfo and pictures are set aside in the batch's backup, so History can put them back.
        var result = await Task.Run(() =>
        {
            var cleanup = EmptyFolderCleaner.DeleteEmpty(
                folders,
                protectedFolders,
                roots,
                leftovers,
                (folder, files) =>
                {
                    var moved = false;
                    OnUi(() => moved = engine.SetAsideLeftovers(journal, folder, files));
                    return moved;
                },
                videos);
            if (recordLeft)
            {
                OnUi(() => engine.RecordFoldersLeft(journal, folders, cleanup, cameBack));
            }

            return cleanup;
        });
        if (recordLeft)
        {
            Changed?.Invoke();
        }

        return result;
    }

    private async Task LookAgainLaterAsync(RenameJournal journal, IReadOnlyList<string> removed, IReadOnlyList<string> roots, DateTimeOffset movedAt)
    {
        try
        {
            if (await WaitForTrackerScanAsync(movedAt))
            {
                await LookAgainAsync(journal, removed, roots);
                await Task.Delay(TimeSpan.FromMinutes(2)); // Jellyfin may still be saving when the tracker finishes.
                await LookAgainAsync(journal, removed, roots);
                return;
            }

            foreach (var wait in WithoutTracker)
            {
                await Task.Delay(wait);
                await LookAgainAsync(journal, removed, roots);
            }
        }
        catch (Exception ex)
        {
            // A background extra: it must never bring the app down.
            logger.LogWarning(ex, "The second look at removed source folders failed");
        }
    }

    /// <summary>Waits until the tracker has finished a scan that started after the move (it rescans Jellyfin first).</summary>
    /// <returns>False without a tracker, when it can't be reached, or when it takes too long.</returns>
    private async Task<bool> WaitForTrackerScanAsync(DateTimeOffset movedAt)
    {
        if (TrackerClient.ParseAddress(tracker.Address) is not { } address || tracker.AccessKey is not { } key)
        {
            return false;
        }

        var until = DateTimeOffset.Now + TrackerPatience;
        while (DateTimeOffset.Now < until)
        {
            await Task.Delay(TrackerPoll);
            try
            {
                var scan = await trackerClient.GetScanAsync(address, key);
                if (!scan.IsRunning && scan.LastStarted >= movedAt.AddSeconds(-30) && scan.LastFinished >= scan.LastStarted)
                {
                    return true;
                }
            }
            catch (TrackerException)
            {
                return false;
            }
        }

        return false;
    }

    private async Task LookAgainAsync(RenameJournal journal, IReadOnlyList<string> removed, IReadOnlyList<string> roots)
    {
        var back = removed.Where(Directory.Exists).ToList();
        if (back.Count == 0 || WasUndone(journal))
        {
            return; // Nothing came back; or Undo put the files back on purpose.
        }

        var cleanup = await RunAsync(journal, back, roots, onUiThread: true, cameBack: true);
        if (cleanup.Deleted.Count > 0 || cleanup.Left.Count > 0)
        {
            Application.Current?.Dispatcher.Invoke(() =>
            {
                Rechecked?.Invoke(journal);
                if (cleanup.Left.Count > 0)
                {
                    CameBack?.Invoke(journal, cleanup.Left);
                }
            });
        }
    }

    /// <summary>Undone from the Rename screen (this journal) or from History (another copy, read from disk).</summary>
    private bool WasUndone(RenameJournal journal)
    {
        if (journal.UndoneBy is not null)
        {
            return true;
        }

        try
        {
            return store.LoadAll().Any(j => j.Id == journal.Id && j.UndoneBy is not null || j.UndoOf == journal.Id);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return true; // Can't tell: leave the folders alone.
        }
    }
}
