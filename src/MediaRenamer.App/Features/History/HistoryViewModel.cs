using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaRenamer.App.Features.Rename.Move;
using MediaRenamer.App.Services.Tracker;
using MediaRenamer.Core.Renaming;
using Microsoft.Extensions.Logging;
using Wpf.Ui;
using Wpf.Ui.Controls;

namespace MediaRenamer.App.Features.History;

/// <summary>
/// History screen: every batch of the last 90 days, newest first, with the details of the selected one and Undo.
/// An undo is a batch of its own, so it shows up in the list too.
/// </summary>
public sealed partial class HistoryViewModel : ObservableObject
{
    private readonly JournalStore _store;
    private readonly RenameEngine _engine;
    private readonly ISnackbarService _snackbar;
    private readonly TrackerNotifier _notifier;
    private readonly SourceFolderCleanup _cleanup;
    private string? _selectId;

    private readonly ILogger<HistoryViewModel> _log;

    public HistoryViewModel(
        JournalStore store, RenameEngine engine, ISnackbarService snackbar, TrackerNotifier notifier, SourceFolderCleanup cleanup,
        FolderAlerts alerts, ILogger<HistoryViewModel> log)
    {
        Alerts = alerts;
        _log = log;
        _cleanup = cleanup;
        _cleanup.Rechecked += async journal =>
        {
            // A later look at the source folders changed a batch on the list: show it now, not on the next visit.
            if (!IsBusy && Items.Any(i => i.Journal.Id == journal.Id))
            {
                await RefreshAsync();
            }
        };
        _store = store;
        _engine = engine;
        _snackbar = snackbar;
        _notifier = notifier;
    }

    public ObservableCollection<HistoryItem> Items { get; } = [];

    /// <summary>The batches with a source folder to look at, for the bar above the list.</summary>
    public FolderAlerts Alerts { get; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UndoCommand), nameof(RetryFailedCommand), nameof(RetryFolderCleanupCommand))]
    private HistoryItem? _selected;

    /// <summary>Files are being put back: the screen is locked until it's done.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UndoCommand), nameof(RetryFailedCommand), nameof(RetryFolderCleanupCommand))]
    private bool _isBusy;

    [ObservableProperty]
    private bool _isEmpty;

    /// <summary>Selects this batch the next time the list is loaded ("View in History").</summary>
    public void Select(string journalId) => _selectId = journalId;

    /// <summary>Reads History again; called each time the screen is shown.</summary>
    public async Task RefreshAsync()
    {
        IReadOnlyList<RenameJournal> journals;
        try
        {
            journals = await Task.Run(() =>
            {
                var all = _store.LoadAll();
                Alerts.Forget(all); // A folder deleted in Explorer since: its warning goes.
                return all;
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ShowError("History couldn't be read", ex.Message);
            return;
        }

        var selectId = _selectId ?? Selected?.Journal.Id;
        _selectId = null;
        Items.Clear();
        foreach (var journal in journals.OrderByDescending(j => j.CreatedAt))
        {
            Items.Add(new HistoryItem(journal, UndoRules.WhyNot(journal, journals)));
        }

        IsEmpty = Items.Count == 0;
        Selected = Items.FirstOrDefault(i => i.Journal.Id == selectId) ?? Items.FirstOrDefault();
        Alerts.Update(journals);
    }

    /// <summary>"Show": selects the next batch with a source folder to look at, from the top again after the last.</summary>
    [RelayCommand]
    private void ShowNextAlert()
    {
        var withAlert = Items.Where(i => i.HasFolderAlert).ToList();
        if (withAlert.Count == 0)
        {
            return;
        }

        var current = Selected is null ? -1 : withAlert.IndexOf(Selected);
        Selected = withAlert[(current + 1) % withAlert.Count];
    }

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private async Task UndoAsync()
    {
        if (Selected is not { } item)
        {
            return;
        }

        if (await RunAsync(() => _engine.Undo(item.Journal)) is { } undo)
        {
            await _cleanup.RemoveCreatedFoldersAsync(item.Journal, undo);
            _selectId = undo.Id;
            await RefreshAsync();
        }
    }

    private bool CanUndo() => !IsBusy && Selected?.CanUndo == true;

    [RelayCommand(CanExecute = nameof(CanRetryFailed))]
    private async Task RetryFailedAsync()
    {
        if (Selected is not { } item)
        {
            return;
        }

        if (await RunAsync(() => { _engine.Run(item.Journal); return item.Journal; }) is not null)
        {
            await RefreshAsync();
        }
    }

    private bool CanRetryFailed() => !IsBusy && Selected?.Result.HasFailures == true && Selected.Journal.UndoneBy is null;

    /// <summary>"Try again" on the source folders the selected move couldn't delete.</summary>
    [RelayCommand(CanExecute = nameof(CanRetryFolderCleanup))]
    private async Task RetryFolderCleanupAsync()
    {
        if (Selected is not { } item)
        {
            return;
        }

        IsBusy = true;
        try
        {
            await _cleanup.RetryAsync(item.Journal);
        }
        finally
        {
            IsBusy = false;
        }

        _selectId = item.Journal.Id;
        await RefreshAsync();
    }

    private bool CanRetryFolderCleanup() => !IsBusy && Selected?.Result.HasFolderProblems == true && Selected.Journal.UndoneBy is null;

    private async Task<RenameJournal?> RunAsync(Func<RenameJournal> run)
    {
        IsBusy = true;
        try
        {
            var journal = await Task.Run(run);
            foreach (var entry in journal.Entries.Where(e => e.State == EntryState.Failed))
            {
                _log.LogWarning("{Action} {Id}: {Source} -> {Target} failed: {Error}", journal.Action, journal.Id, entry.SourcePath, entry.TargetPath, entry.Error);
            }

            _notifier.BatchFinished(journal);
            return journal;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ShowError("Nothing was changed", $"The history couldn't be saved, so no file was touched. {ex.Message}");
            return null;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void ShowError(string title, string message)
    {
        _log.LogError("{Title}: {Message}", title, message);
        _snackbar.Show(title, message, ControlAppearance.Danger, new SymbolIcon(SymbolRegular.ErrorCircle24), TimeSpan.FromSeconds(6));
    }
}
