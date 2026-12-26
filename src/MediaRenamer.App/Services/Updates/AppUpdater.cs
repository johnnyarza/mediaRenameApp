using System.IO;
using System.Net.Http;
using MediaRenamer.Core.Settings;
using Microsoft.Extensions.Logging;
using Velopack;
using Velopack.Exceptions;
using Velopack.Sources;

namespace MediaRenamer.App.Services.Updates;

/// <summary>
/// App updates with Velopack from the GitHub Releases of the public repo: looks for a newer version, downloads it in the
/// background, and installs it on a restart (only the changed parts when a delta package is there). Settings, History
/// and the watch list live in %AppData%, outside the install folder, so updates never touch them. Works only in the
/// installed app (MediaRenamer-win-Setup.exe), not under the debugger.
/// </summary>
public sealed class AppUpdater(SettingsService settings, ILogger<AppUpdater> log)
{
    public const string RepoUrl = "https://github.com/johnnyarza/mediaRenameApp";

    private readonly SemaphoreSlim _gate = new(1, 1);
    private UpdateInfo? _ready;

    /// <summary>A new version was downloaded and is ready to install; raised on the thread that looked.</summary>
    public event Action<UpdateCheck>? Ready;

    /// <summary>Started from an install, so updates apply.</summary>
    public bool IsInstalled => Manager().IsInstalled;

    /// <summary>The installed version ("1.0.0-beta.2"); null when not installed.</summary>
    public string? CurrentVersion => Manager().CurrentVersion?.ToString();

    /// <summary>What was found ready to install, if anything; kept until the restart.</summary>
    public UpdateCheck? Pending { get; private set; }

    /// <summary>Looks for a newer version and downloads it. One look at a time: a second call waits for the first.</summary>
    /// <param name="progress">Download progress, 0 to 100.</param>
    public async Task<UpdateCheck> CheckAsync(Action<int>? progress = null, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (Pending is { } pending)
            {
                return pending; // Already downloaded: nothing more to fetch until the restart.
            }

            var manager = Manager();
            if (!manager.IsInstalled)
            {
                return new UpdateCheck(UpdateStatus.NotInstalled);
            }

            if (await manager.CheckForUpdatesAsync() is not { } update)
            {
                return new UpdateCheck(UpdateStatus.UpToDate);
            }

            await manager.DownloadUpdatesAsync(update, progress, cancellationToken);
            _ready = update;
            var release = update.TargetFullRelease;
            Pending = new UpdateCheck(UpdateStatus.Ready, release.Version.ToString(), release.NotesMarkdown);
            log.LogInformation("Update {Version} downloaded, ready to install", Pending.Version);
            Ready?.Invoke(Pending);
            return Pending;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or NotInstalledException or AcquireLockFailedException
            or InvalidOperationException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            log.LogWarning(ex, "Looking for updates failed");
            return new UpdateCheck(UpdateStatus.Failed, Error: ex is HttpRequestException or TaskCanceledException
                ? "GitHub couldn't be reached. Check the internet connection."
                : ex.Message);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Hands the downloaded version to Velopack's updater, which waits for the app to close, installs it and starts it
    /// again. The caller closes the app right after.
    /// </summary>
    /// <returns>False when nothing is downloaded yet.</returns>
    public bool PrepareRestart()
    {
        if (_ready is not { } update)
        {
            return false;
        }

        Manager().WaitExitThenApplyUpdates(update.TargetFullRelease, silent: false, restart: true);
        return true;
    }

    // Made each time: "Include pre-releases" may have changed. A beta always looks at betas, so it can reach the next one.
    private UpdateManager Manager()
    {
        var current = new UpdateManager(new GithubSource(RepoUrl, null, prerelease: false));
        var onBeta = current.CurrentVersion?.ToString().Contains('-', StringComparison.Ordinal) == true;
        return settings.Current.Updates.IncludePreReleases || onBeta
            ? new UpdateManager(new GithubSource(RepoUrl, null, prerelease: true))
            : current;
    }
}
