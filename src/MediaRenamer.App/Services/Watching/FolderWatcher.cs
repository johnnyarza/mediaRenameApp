using System.IO;
using MediaRenamer.Core.Files;
using MediaRenamer.Core.Settings;
using MediaRenamer.Core.Watching;
using Microsoft.Extensions.Logging;

namespace MediaRenamer.App.Services.Watching;

/// <summary>
/// Settings → Watch folder, while the app runs (also from the tray): looks at the watched folders every minute, and
/// soon after Windows says something changed there (unreliable for network folders, hence the regular look). Finished
/// downloads are handed to the Rename screen. "Check now" (<see cref="CheckNowAsync"/>) looks at once, quickly.
/// </summary>
public sealed class FolderWatcher(SettingsService settings, WatchLedger ledger, ILogger<FolderWatcher> logger) : IDisposable
{
    private static readonly TimeSpan Every = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan WhileSettling = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan AfterChange = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan FirstAfter = TimeSpan.FromSeconds(10);

    private readonly CancellationTokenSource _stop = new();
    private readonly List<FileSystemWatcher> _watchers = [];
    private IReadOnlyList<string> _watched = [];
    private TaskCompletionSource _wake = NewWake();
    private TaskCompletionSource<WatchRound>? _checkNow;

    /// <param name="handOver">
    /// Called on the UI thread with finished files; returns false when they can't be taken now (they come back next time).
    /// </param>
    public void Start(Func<IReadOnlyList<string>, Task<bool>> handOver)
    {
        var ui = SynchronizationContext.Current ?? throw new InvalidOperationException("Start the watcher on the UI thread.");
        settings.Changed += (_, _) => _wake.TrySetResult();
        _ = Task.Run(() => RunAsync(ui, handOver));
    }

    /// <summary>
    /// "Check now": looks at the watched folders at once, then again after <see cref="DownloadWatch.QuickSettleTime"/>,
    /// and hands over the files that stayed the same. Returns what it found (the finished files go to the list as usual).
    /// </summary>
    public Task<WatchRound> CheckNowAsync()
    {
        var request = new TaskCompletionSource<WatchRound>(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = Interlocked.CompareExchange(ref _checkNow, request, null) ?? request; // A check already asked for is shared.
        _wake.TrySetResult();
        return pending.Task;
    }

    private async Task RunAsync(SynchronizationContext ui, Func<IReadOnlyList<string>, Task<bool>> handOver)
    {
        var watch = new DownloadWatch(ledger, ListFolder, TimeProvider.System);
        try
        {
            await Task.Delay(FirstAfter, _stop.Token);
            while (true)
            {
                var wake = _wake = NewWake();
                var current = settings.Current.Watch;
                var folders = current.Enabled ? current.Folders : [];
                Follow(folders);
                var check = Interlocked.Exchange(ref _checkNow, null);

                var round = WatchRound.Nothing;
                try
                {
                    round = folders.Count == 0 ? WatchRound.Nothing : watch.Look(folders, quick: check is not null);
                    if (check is not null && round.Settling)
                    {
                        // Look again in a moment: what stayed the same is finished.
                        await Task.Delay(DownloadWatch.QuickSettleTime, _stop.Token);
                        var again = watch.Look(folders, quick: true);
                        round = again with { Finished = [.. round.Finished, .. again.Finished] };
                    }

                    if (round.Finished.Count > 0 || round.Settling)
                    {
                        logger.LogInformation("Watch folder: {Finished} finished, settling: {Settling}", round.Finished.Count, round.Settling);
                    }

                    if (round.Finished.Count > 0 && await OnUiAsync(ui, () => handOver([.. round.Finished.Select(f => f.Path)])))
                    {
                        ledger.Record(round.Finished, TimeProvider.System.GetUtcNow());
                    }

                    check?.TrySetResult(round);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogWarning(ex, "A look at the watch folder failed; trying again later");
                    check?.TrySetException(ex);
                }

                var delay = folders.Count == 0 ? Timeout.InfiniteTimeSpan : round.Settling ? WhileSettling : Every;
                await Task.WhenAny(wake.Task, Task.Delay(delay, _stop.Token));
                _stop.Token.ThrowIfCancellationRequested();
                if (wake.Task.IsCompleted && Volatile.Read(ref _checkNow) is null)
                {
                    await Task.Delay(AfterChange, _stop.Token); // A download finishing touches its file several times.
                }
            }
        }
        catch (OperationCanceledException)
        {
            // The app is closing.
        }
    }

    // Read each time, so a change to the video or music types applies at the next look.
    private IReadOnlyList<WatchedFile> ListFolder(string folder) => WatchFolderLister.List(
        folder,
        ExtensionList.Parse(settings.Current.Files.VideoExtensions),
        ExtensionList.Parse(settings.Current.Files.MusicExtensions));

    // Windows change notifications for the watched folders, renewed when the folders change.
    private void Follow(IReadOnlyList<string> folders)
    {
        if (folders.SequenceEqual(_watched, StringComparer.OrdinalIgnoreCase))
        {
            return;
        }

        StopFollowing();
        _watched = folders;
        foreach (var folder in folders)
        {
            try
            {
                var watcher = new FileSystemWatcher(folder)
                {
                    IncludeSubdirectories = true,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.Size | NotifyFilters.LastWrite,
                };
                watcher.Created += (_, _) => _wake.TrySetResult();
                watcher.Renamed += (_, _) => _wake.TrySetResult();
                watcher.Changed += (_, _) => _wake.TrySetResult();
                watcher.EnableRaisingEvents = true;
                _watchers.Add(watcher);
            }
            catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException)
            {
                logger.LogInformation(ex, "No change notifications for {Folder}; it is still looked at every few minutes", folder);
            }
        }
    }

    private void StopFollowing()
    {
        foreach (var watcher in _watchers)
        {
            watcher.Dispose();
        }

        _watchers.Clear();
    }

    private static Task<bool> OnUiAsync(SynchronizationContext ui, Func<Task<bool>> run)
    {
        var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        ui.Post(async _ =>
        {
            try
            {
                done.SetResult(await run());
            }
            catch (Exception ex)
            {
                done.SetException(ex);
            }
        }, null);
        return done.Task;
    }

    private static TaskCompletionSource NewWake() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    public void Dispose()
    {
        _stop.Cancel();
        StopFollowing();
        _stop.Dispose();
    }
}
