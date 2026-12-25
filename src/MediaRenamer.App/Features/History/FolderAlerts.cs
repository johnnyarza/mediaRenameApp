using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using MediaRenamer.App.Features.Rename.Move;
using MediaRenamer.App.Services.Notifications;
using MediaRenamer.Core.Library;
using MediaRenamer.Core.Renaming;
using Microsoft.Extensions.Logging;

namespace MediaRenamer.App.Features.History;

/// <summary>
/// The batches with a source folder to look at: one that couldn't be deleted, or one that came back after Jellyfin's
/// rescan. Counted for the badge on History in the menu and the bar on the History screen, so nobody has to open every
/// batch to find them. A folder came back gives a Windows notification too. A warning goes when its folder does
/// (deleted in Explorer, or by Try again), and with Undo.
/// </summary>
public sealed partial class FolderAlerts : ObservableObject
{
    private readonly JournalStore _store;
    private readonly RenameEngine _engine;
    private readonly ILogger<FolderAlerts> _log;

    public FolderAlerts(JournalStore store, RenameEngine engine, SourceFolderCleanup cleanup, DesktopNotifier notifier, ILogger<FolderAlerts> log)
    {
        _store = store;
        _engine = engine;
        _log = log;
        cleanup.Changed += () => _ = RefreshAsync();
        cleanup.CameBack += (journal, folders) => notifier.Show(
            folders.Count == 1 ? "A source folder came back" : $"{folders.Count} source folders came back",
            folders.Count == 1
                ? $"\"{Path.GetFileName(folders[0].Folder)}\" appeared again after Jellyfin's scan and was kept: it holds other files now. Have a look in History."
                : "They appeared again after Jellyfin's scan and were kept: they hold other files now. Have a look in History.",
            new NotificationClick(NotificationClick.History, journal.Id));
    }

    /// <summary>How many batches have a folder to look at.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAlerts), nameof(Text))]
    private int _count;

    public bool HasAlerts => Count > 0;

    /// <summary>"1 batch has a source folder to look at."</summary>
    public string Text => Count == 1 ? "1 batch has a source folder to look at." : $"{Count} batches have a source folder to look at.";

    /// <summary>A batch with a folder to look at: not undone, and the folder still there.</summary>
    public static bool HasAlert(RenameJournal journal) => journal.UndoneBy is null && journal.FoldersLeft.Any(f => f.IsProblem);

    /// <summary>Reads History and counts again; at startup and after each clean-up.</summary>
    public async Task RefreshAsync()
    {
        try
        {
            var journals = await Task.Run(() =>
            {
                var all = _store.LoadAll();
                Forget(all);
                return all;
            });
            Update(journals);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log.LogWarning(ex, "History couldn't be read to count the source folders to look at");
        }
    }

    /// <summary>Drops the folders left that are gone since; off the UI thread (it looks at the server).</summary>
    public void Forget(IEnumerable<RenameJournal> journals)
    {
        foreach (var journal in journals.Where(j => j.FoldersLeft.Count > 0))
        {
            _engine.ForgetFoldersGone(journal);
        }
    }

    /// <summary>Counts from journals just read (History's own refresh).</summary>
    public void Update(IEnumerable<RenameJournal> journals)
    {
        var count = journals.Count(HasAlert);
        if (Application.Current?.Dispatcher is { } dispatcher && !dispatcher.CheckAccess())
        {
            dispatcher.Invoke(() => Count = count);
        }
        else
        {
            Count = count;
        }
    }
}
