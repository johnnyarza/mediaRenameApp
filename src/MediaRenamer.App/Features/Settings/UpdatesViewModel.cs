using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediaRenamer.App.Features.History;
using MediaRenamer.App.Features.Rename;
using MediaRenamer.App.Services;
using MediaRenamer.App.Services.Notifications;
using MediaRenamer.App.Services.Updates;
using MediaRenamer.Core.Settings;
using Wpf.Ui;
using Wpf.Ui.Controls;

namespace MediaRenamer.App.Features.Settings;

/// <summary>
/// Settings → About → Updates: the installed version, Check for updates, and "Restart to update" once a new version is
/// downloaded. Looks by itself a minute after start and once a day while the app runs (a setting turns that off), and
/// says so with a Windows notification. Never restarts by itself, and never while files are being renamed or moved.
/// </summary>
public sealed partial class UpdatesViewModel : ObservableObject
{
    private static readonly TimeSpan FirstLook = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Every = TimeSpan.FromDays(1);

    private readonly AppUpdater _updater;
    private readonly SettingsService _settings;
    private readonly RenameLists _lists;
    private readonly HistoryViewModel _history;
    private readonly AppExit _exit;
    private readonly DesktopNotifier _notifier;
    private readonly ISnackbarService _snackbar;
    private bool _isLoading;

    public UpdatesViewModel(
        AppUpdater updater, SettingsService settings, RenameLists lists, HistoryViewModel history, AppExit exit, DesktopNotifier notifier,
        ISnackbarService snackbar)
    {
        _updater = updater;
        _settings = settings;
        _lists = lists;
        _history = history;
        _exit = exit;
        _notifier = notifier;
        _snackbar = snackbar;
        IsInstalled = updater.IsInstalled;
        Status = IsInstalled
            ? $"Version {updater.CurrentVersion}."
            : "Updates work in the installed app (MediaRenamer-win-Setup.exe from the Releases page), not in a copy run on its own.";
        Load(settings.Current.Updates);
        settings.Changed += (_, s) => Load(s.Updates);
    }

    /// <summary>Started from an install: the update controls apply.</summary>
    public bool IsInstalled { get; }

    /// <summary>"Version 1.0.0-beta.2. Up to date." / "Version 1.0.0-beta.3 is ready." / why the look failed.</summary>
    [ObservableProperty]
    private string _status;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CheckCommand))]
    private bool _isChecking;

    /// <summary>Download progress, 0 to 100.</summary>
    [ObservableProperty]
    private int _progress;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RestartCommand), nameof(CheckCommand))]
    private bool _isReady;

    /// <summary>The new version's release notes, when it has some.</summary>
    [ObservableProperty]
    private string? _releaseNotes;

    [ObservableProperty]
    private bool _checkAutomatically;

    [ObservableProperty]
    private bool _includePreReleases;

    /// <summary>Starts the automatic looks; once, after the main window is up.</summary>
    public void Start()
    {
        if (!IsInstalled)
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            await Task.Delay(FirstLook);
            using var timer = new PeriodicTimer(Every);
            do
            {
                if (_settings.Current.Updates.CheckAutomatically && !IsReady)
                {
                    await System.Windows.Application.Current.Dispatcher.InvokeAsync(() => LookAsync(userAsked: false)).Task.Unwrap();
                }
            }
            while (await timer.WaitForNextTickAsync());
        });
    }

    [RelayCommand(CanExecute = nameof(CanCheck))]
    private Task CheckAsync() => LookAsync(userAsked: true);

    private bool CanCheck() => IsInstalled && !IsChecking && !IsReady;

    private async Task LookAsync(bool userAsked)
    {
        IsChecking = true;
        Progress = 0;
        if (userAsked)
        {
            Status = "Looking for a new version…";
        }

        try
        {
            var result = await _updater.CheckAsync(p => System.Windows.Application.Current.Dispatcher.BeginInvoke(() => Progress = p));
            switch (result.Status)
            {
                case UpdateStatus.Ready:
                    Ready(result, tell: !userAsked);
                    break;
                case UpdateStatus.UpToDate:
                    Status = $"Version {_updater.CurrentVersion}. Up to date.";
                    break;
                case UpdateStatus.Failed when userAsked:
                    Status = $"Couldn't look for updates: {result.Error}";
                    break;
            }
        }
        finally
        {
            IsChecking = false;
        }
    }

    private void Ready(UpdateCheck result, bool tell)
    {
        IsReady = true;
        ReleaseNotes = string.IsNullOrWhiteSpace(result.Notes) ? null : result.Notes.Trim();
        Status = $"Version {result.Version} is ready. Restart to update: settings and history stay as they are.";
        if (tell)
        {
            _notifier.Show(
                $"Media Renamer {result.Version} is ready",
                "Restart the app to update. Settings and history stay as they are.",
                new NotificationClick(NotificationClick.Update),
                new NotificationButton("Restart now", new NotificationClick(NotificationClick.Update)));
        }
    }

    /// <summary>Closes the app and lets Velopack install the new version and start it again.</summary>
    [RelayCommand(CanExecute = nameof(IsReady))]
    public void Restart()
    {
        if (_lists.AnyRenaming || _history.IsBusy)
        {
            _snackbar.Show(
                "Not now",
                "Files are being renamed or moved. Restart to update once they are done.",
                ControlAppearance.Caution,
                new SymbolIcon(SymbolRegular.Warning24),
                TimeSpan.FromSeconds(5));
            return;
        }

        if (_updater.PrepareRestart())
        {
            _exit.Exit();
        }
    }

    partial void OnCheckAutomaticallyChanged(bool value) => Save();

    partial void OnIncludePreReleasesChanged(bool value) => Save();

    private void Load(UpdateSettings updates)
    {
        _isLoading = true;
        CheckAutomatically = updates.CheckAutomatically;
        IncludePreReleases = updates.IncludePreReleases;
        _isLoading = false;
    }

    private void Save()
    {
        if (!_isLoading)
        {
            _settings.Update(s => s with { Updates = new UpdateSettings { CheckAutomatically = CheckAutomatically, IncludePreReleases = IncludePreReleases } });
        }
    }
}
