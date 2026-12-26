using System.IO;
using System.Windows;
using System.Windows.Threading;
using MediaRenamer.App.Features.History;
using MediaRenamer.App.Features.Rename;
using MediaRenamer.App.Features.Settings;
using MediaRenamer.App.Features.Tracking;
using MediaRenamer.App.Hosting;
using MediaRenamer.App.Services;
using MediaRenamer.App.Services.Explorer;
using MediaRenamer.App.Services.Logging;
using MediaRenamer.App.Services.Notifications;
using MediaRenamer.App.Services.Theming;
using MediaRenamer.App.Services.Tracker;
using MediaRenamer.App.Services.Tray;
using MediaRenamer.App.Services.Watching;
using MediaRenamer.App.Shell;
using MediaRenamer.Core;
using MediaRenamer.Core.Files;
using MediaRenamer.Core.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Wpf.Ui;

namespace MediaRenamer.App;

/// <summary>
/// Entry point: builds the service container, applies the saved theme and shows the main window.
/// Service registrations live in <see cref="ServiceCollectionExtensions"/>.
/// </summary>
public partial class App : Application
{
    private readonly IHost _host;
    private readonly ArrivingPaths _arriving = new();
    private readonly SemaphoreSlim _adding = new(1, 1);
    private SingleInstance? _instance;
    private bool _exiting;
    private string? _explorerMenuApplied;

    public App()
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            ContentRootPath = AppContext.BaseDirectory,
            DisableDefaults = true,
        });

        builder.Logging.AddDebug();
        builder.Logging.AddProvider(new FileLoggerProvider(AppPaths.LogDirectory));
        // The app's own messages from Information up; the libraries' only when something is wrong.
        builder.Logging.SetMinimumLevel(LogLevel.Warning);
        builder.Logging.AddFilter("MediaRenamer", LogLevel.Information);
        builder.Services.AddMediaRenamer();

        _host = builder.Build();
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            _host.Services.GetService<ILogger<App>>()?.LogCritical(args.ExceptionObject as Exception, "Crash outside the window's thread");
        TaskScheduler.UnobservedTaskException += (_, args) =>
            _host.Services.GetService<ILogger<App>>()?.LogError(args.Exception, "Background task failed");
        MotionDurations.Apply(Resources);

        // Started by Windows for a click on a notification: the click arrives through DesktopNotifier, not as a path.
        var paths = e.Args.Where(a => a != StartWithWindows.TraySwitch && !a.StartsWith(DesktopNotifier.ActivatedSwitch, StringComparison.OrdinalIgnoreCase)).ToList();
        _instance = new SingleInstance();
        if (!_instance.IsFirst && SingleInstance.SendToFirst(paths))
        {
            Shutdown(0); // The copy already running shows its window (and takes the paths).
            return;
        }

        // Listen from the start: Explorer starts one copy per selected file, all at once, while this one is still starting.
        if (_instance.IsFirst)
        {
            _instance.Listen(_arriving.Add);
        }

        try
        {
            _host.Start();
            _host.Services.GetRequiredService<ILogger<App>>().LogInformation(
                "Media Renamer {Version} started", typeof(App).Assembly.GetName().Version?.ToString(3));

            var window = _host.Services.GetRequiredService<MainWindow>();
            MainWindow = window;

            var settings = _host.Services.GetRequiredService<SettingsService>();
            _host.Services.GetRequiredService<AppThemeService>().Apply(settings.Current.Theme);

            SetUpNotifications();

            SetUpTray(window, settings);
            SetUpUpdates();
            SetUpExplorerMenu(settings);
            var rename = _host.Services.GetRequiredService<RenameViewModel>();
            _arriving.DeliverTo(args => Dispatcher.BeginInvoke(async () =>
            {
                ShowWindow();
                if (args.Count > 0)
                {
                    _host.Services.GetRequiredService<INavigationService>().Navigate(typeof(RenamePage));
                    await AddPathsInTurnAsync(rename, args);
                }
            }));

            // Started with Windows: stay in the tray until the icon is clicked.
            if (!(e.Args.Contains(StartWithWindows.TraySwitch) && settings.Current.Desktop.RunInTray))
            {
                window.Show();
            }

            _ = PrepareRenameAsync(rename, [.. paths]);
            SetUpWatchFolder(_host.Services.GetRequiredKeyedService<RenameViewModel>(RenameViewModel.WatchKey));
        }
        catch (Exception ex)
        {
            // Without a main window there's nothing to keep running, so report and exit.
            MessageBox.Show(
                $"Media Renamer couldn't start:\n\n{ex.Message}",
                "Media Renamer",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    /// <summary>
    /// First puts right a rename interrupted last time (the app closed in the middle), then adds the files or
    /// folders given on the command line ("MediaRenamer.exe D:\Downloads\Show") to the list.
    /// </summary>
    private async Task PrepareRenameAsync(RenameViewModel rename, string[] args)
    {
        await rename.RecoverInterruptedAsync();
        if (args.Length > 0)
        {
            await AddPathsInTurnAsync(rename, args);
        }
    }

    /// <summary>
    /// Settings → Watch folder: finished downloads go to the Watch folder page, matched and ready to check, with a Windows
    /// notification from the tray icon that opens it. Nothing is renamed until Rename is pressed, unless "Rename and move
    /// automatically" is on: then the Ready ones are renamed and moved, and the page shows that batch with its Undo button.
    /// </summary>
    private void SetUpWatchFolder(RenameViewModel watchList)
    {
        var notifier = _host.Services.GetRequiredService<DesktopNotifier>();
        _host.Services.GetRequiredService<FolderWatcher>().Start(async files =>
        {
            WatchRun? run;
            await _adding.WaitAsync();
            try
            {
                run = await watchList.AddFoundAsync(files);
            }
            finally
            {
                _adding.Release();
            }

            if (run is null)
            {
                return false;
            }

            if (run.Added == 0)
            {
                return true; // Already in a list.
            }

            var (title, text) = WatchNotification(run);
            var open = new NotificationClick(NotificationClick.WatchFolder);
            NotificationButton[] buttons = run.UndoBatchId is { } batch
                ? [new("Open", open), new("Undo", new NotificationClick(NotificationClick.Undo, batch))]
                : [new("Open", open)];
            notifier.Show(title, text, open, buttons);
            return true;
        });
    }

    private static (string Title, string Text) WatchNotification(WatchRun run)
    {
        if (run.Renamed == 0)
        {
            return (
                $"{run.Count(run.Added, "new")} found",
                run.AutoRenameOn
                    ? "They are on the Watch folder page: check them there before they are renamed."
                    : "They are on the Watch folder page, matched and ready to check. Nothing is renamed until you press Rename.");
        }

        var title = run.Moved ? $"{run.Count(run.Renamed)} renamed and moved" : $"{run.Count(run.Renamed)} renamed";
        var waiting = run.Waiting switch
        {
            0 => string.Empty,
            1 => " 1 more needs checking on the Watch folder page.",
            var n => $" {n} more need checking on the Watch folder page.",
        };
        var notMoved = run.Moved ? string.Empty : " They weren't moved: check the library folders in Settings.";
        return (title, $"Open the Watch folder page to see what changed.{notMoved}{waiting}");
    }

    /// <summary>One batch at a time, so files that arrive while another batch is read aren't added twice.</summary>
    private async Task AddPathsInTurnAsync(RenameViewModel rename, IReadOnlyList<string> paths)
    {
        await _adding.WaitAsync();
        try
        {
            await rename.AddPathsAsync(paths);
        }
        finally
        {
            _adding.Release();
        }
    }

    /// <summary>
    /// "Rename with Media Renamer" in Explorer follows Settings → Windows integration and the video file types. It is
    /// written again at each start while it is on, with this exe's path (the app can be moved).
    /// </summary>
    private void SetUpExplorerMenu(SettingsService settings)
    {
        Apply(settings.Current);
        settings.Changed += (_, s) => Apply(s);

        void Apply(AppSettings current)
        {
            var enabled = current.Desktop.ExplorerMenu;
            var extensions = ExtensionList.Normalize(current.Files.VideoExtensions);
            var wanted = enabled ? extensions : string.Empty;
            if (wanted == _explorerMenuApplied)
            {
                return; // Only when it or the file types change, not on every setting.
            }

            try
            {
                // Off at the first start leaves nothing to remove unless an earlier copy wrote it: removing is cheap anyway.
                ExplorerMenuRegistry.Apply(enabled, ExtensionList.Parse(extensions));
                _explorerMenuApplied = wanted;
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
            {
                _host.Services.GetService<ILogger<App>>()?.LogWarning(ex, "The Explorer menu entry couldn't be changed");
            }
        }
    }

    /// <summary>
    /// The tray icon follows Settings → Windows integration: with "Run in the system tray", closing the window hides it
    /// and the app keeps running (Exit in the icon's menu closes it); notifications from the tracker come through the icon.
    /// </summary>
    private void SetUpTray(MainWindow window, SettingsService settings)
    {
        var tray = _host.Services.GetRequiredService<TrayIcon>();
        tray.OpenRequested += (_, _) => ShowWindow();
        tray.ExitRequested += (_, _) =>
        {
            _exiting = true;
            Shutdown();
        };

        Apply(settings.Current.Desktop);
        settings.Changed += (_, s) => Apply(s.Desktop);

        var toldAboutTray = false;
        window.Closing += (_, e) =>
        {
            if (_exiting || !settings.Current.Desktop.RunInTray)
            {
                return;
            }

            e.Cancel = true;
            window.Hide();
            if (!toldAboutTray)
            {
                toldAboutTray = true;
                _host.Services.GetRequiredService<DesktopNotifier>().Show(
                    "Media Renamer is still running",
                    "It's in the system tray. Right-click its icon and choose Exit to close it.",
                    NotificationClick.Open);
            }
        };

        _host.Services.GetRequiredService<TrackerNotificationPoller>().Start();

        void Apply(DesktopSettings desktop)
        {
            tray.IsVisible = desktop.RunInTray;
            try
            {
                StartWithWindows.Apply(desktop.RunInTray && desktop.StartWithWindows);
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
            {
                _host.Services.GetService<ILogger<App>>()?.LogWarning(ex, "Start with Windows couldn't be changed");
            }
        }
    }

    /// <summary>
    /// Clicks on the app's Windows notifications: open the window on the page the notification is about. Windows starts
    /// the app for a click from the notification centre when it isn't running; the click then arrives here at startup.
    /// </summary>
    private void SetUpNotifications()
    {
        var notifier = _host.Services.GetRequiredService<DesktopNotifier>();
        notifier.Clicked += click =>
        {
            ShowWindow();

            // After the window has loaded: a window shown for the first time opens the Rename page when it loads.
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, async () =>
            {
                var navigation = _host.Services.GetRequiredService<INavigationService>();
                switch (click.Action)
                {
                    case NotificationClick.WatchFolder:
                        navigation.Navigate(typeof(WatchFolderPage));
                        break;
                    case NotificationClick.Undo:
                        navigation.Navigate(typeof(WatchFolderPage));
                        await _host.Services.GetRequiredKeyedService<RenameViewModel>(RenameViewModel.WatchKey).UndoFromNotificationAsync(click.Value);
                        break;
                    case NotificationClick.Update:
                        navigation.Navigate(typeof(SettingsPage));
                        _host.Services.GetRequiredService<UpdatesViewModel>().Restart();
                        break;
                    case NotificationClick.History:
                        _host.Services.GetRequiredService<HistoryViewModel>().Select(click.Value);
                        navigation.Navigate(typeof(HistoryPage));
                        await _host.Services.GetRequiredService<HistoryViewModel>().RefreshAsync();
                        break;
                    case NotificationClick.TrackerPage:
                        navigation.Navigate(typeof(TrackingPage));
                        _host.Services.GetRequiredService<TrackingViewModel>().OpenPage(click.Value);
                        break;
                }
            });
        };
        notifier.Start();
    }

    /// <summary>App updates: "Restart to update" closes the app for real (not to the tray), and the daily looks start.</summary>
    private void SetUpUpdates()
    {
        _host.Services.GetRequiredService<AppExit>().Requested += () =>
        {
            _exiting = true;
            Shutdown();
        };
        _host.Services.GetRequiredService<UpdatesViewModel>().Start();
    }

    private void ShowWindow()
    {
        if (MainWindow is not { } window)
        {
            return;
        }

        window.Show();
        if (window.WindowState == WindowState.Minimized)
        {
            window.WindowState = WindowState.Normal;
        }

        window.Activate();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _exiting = true;
        _instance?.Dispose();
        _arriving.Dispose();
        _host.Dispose(); // Also removes the tray icon (TrayIcon is disposed with the container).
        base.OnExit(e);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _host.Services.GetService<ILogger<App>>()?.LogError(e.Exception, "Unhandled exception");

        MessageBox.Show(
            $"Something went wrong:\n\n{e.Exception.Message}\n\nThe app will keep running, but save your work.",
            "Media Renamer",
            MessageBoxButton.OK,
            MessageBoxImage.Error);

        e.Handled = true;
    }
}
