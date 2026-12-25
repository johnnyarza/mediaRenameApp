using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaRenamer.App.Services.Watching;
using MediaRenamer.Core.Settings;
using Microsoft.Extensions.Logging;
using Wpf.Ui;
using Wpf.Ui.Controls;

namespace MediaRenamer.App.Features.Rename;

/// <summary>
/// "Check now" on the Watch folder page: looks at the watched folders at once instead of at the next minute, and says
/// what it found. Finished files arrive in the list the usual way (<see cref="FolderWatcher"/>).
/// </summary>
public sealed partial class WatchFolderCheck(FolderWatcher watcher, SettingsService settings, ISnackbarService snackbar, ILogger<WatchFolderCheck> log)
    : ObservableObject
{
    /// <summary>A check is running (about 5 seconds): the button waits.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CheckCommand))]
    private bool _isChecking;

    [RelayCommand(CanExecute = nameof(CanCheck))]
    private async Task CheckAsync()
    {
        var watch = settings.Current.Watch;
        if (!watch.Enabled || watch.Folders.Count == 0)
        {
            Tell("Nothing to check", watch.Enabled ? "Add a folder to watch in Settings first." : "Turn the watch folder on in Settings first.");
            return;
        }

        IsChecking = true;
        try
        {
            var round = await watcher.CheckNowAsync();
            var found = round.Finished.Count;
            if (round.Unreadable && found == 0)
            {
                Tell("The watch folder couldn't be read", "Check the connection to the server, then try again.", ControlAppearance.Caution);
            }
            else if (found > 0)
            {
                Tell(found == 1 ? "1 new file" : $"{found} new files", "Matched in the list, ready to check.", ControlAppearance.Success);
            }
            else if (round.Downloading > 0 || round.Settling)
            {
                var count = Math.Max(round.Downloading, 1);
                Tell(
                    count == 1 ? "A download is still running" : $"{count} downloads are still running",
                    "They show up here once they are finished.");
            }
            else
            {
                Tell("Nothing new", "No finished downloads in the watched folders.");
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning(ex, "Check now on the watch folder failed");
            Tell("The watch folder couldn't be checked", ex.Message, ControlAppearance.Caution);
        }
        finally
        {
            IsChecking = false;
        }
    }

    private bool CanCheck() => !IsChecking;

    private void Tell(string title, string message, ControlAppearance appearance = ControlAppearance.Info) =>
        snackbar.Show(title, message, appearance, new SymbolIcon(appearance switch
        {
            ControlAppearance.Success => SymbolRegular.CheckmarkCircle24,
            ControlAppearance.Caution => SymbolRegular.Warning24,
            _ => SymbolRegular.Info24,
        }), TimeSpan.FromSeconds(4));
}
