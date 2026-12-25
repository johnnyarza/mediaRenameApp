using System.ComponentModel;
using System.Windows;
using MediaRenamer.App.Features.History;
using MediaRenamer.App.Features.Rename;
using MediaRenamer.App.Features.Settings;
using MediaRenamer.App.Features.Setup;
using MediaRenamer.App.Services.Layout;
using MediaRenamer.App.Services.Theming;
using MediaRenamer.App.Services.Tracker;
using Microsoft.Extensions.DependencyInjection;
using Wpf.Ui;
using Wpf.Ui.Abstractions;

namespace MediaRenamer.App.Shell;

public partial class MainWindow
{
    private readonly LayoutService _layout;
    private readonly SettingsPage _settingsPage;

    public MainWindow(
        INavigationViewPageProvider pages,
        INavigationService navigation,
        ISnackbarService snackbar,
        IContentDialogService dialogs,
        LayoutService layout,
        SetupView setup,
        TrackerHealthMonitor trackerHealth,
        SettingsPage settingsPage,
        FolderAlerts folderAlerts,
        [FromKeyedServices(RenameViewModel.WatchKey)] RenameViewModel watchList)
    {
        _layout = layout;
        _settingsPage = settingsPage;

        InitializeComponent();
        TrackerStatusItem.DataContext = trackerHealth;
        WatchFolderItem.DataContext = watchList;
        HistoryNavItem.DataContext = folderAlerts;
        Activated += (_, _) => trackerHealth.CheckIfStale();
        WindowBackdropType = AppThemeService.Backdrop;

        // Pages are created by the DI container, so they get their view models injected.
        RootNavigation.SetPageProviderService(pages);
        navigation.SetNavigationControl(RootNavigation);
        snackbar.SetSnackbarPresenter(SnackbarPresenter);
        dialogs.SetDialogHost(RootContentDialogHost);

        _layout.PropertyChanged += OnLayoutChanged;
        SizeChanged += (_, e) => _layout.Update(e.NewSize.Width);
        Loaded += (_, _) =>
        {
            _layout.Update(ActualWidth);
            ApplyBreakpoint(_layout.Breakpoint);
            trackerHealth.Start();
            _ = folderAlerts.RefreshAsync();
            if (setup.ViewModel.IsNeeded)
            {
                ShowSetup(setup);
            }
            else
            {
                RootNavigation.Navigate(typeof(RenamePage));
            }
        };
    }

    /// <summary>Shows the first-run setup over the whole window; Start hides it and opens the Rename page.</summary>
    private void ShowSetup(SetupView setup)
    {
        RootNavigation.Visibility = Visibility.Collapsed;
        SetupHost.Content = setup;
        SetupHost.Visibility = Visibility.Visible;

        setup.ViewModel.Completed += (_, _) =>
        {
            SetupHost.Visibility = Visibility.Collapsed;
            SetupHost.Content = null;
            RootNavigation.Visibility = Visibility.Visible;
            RootNavigation.Navigate(typeof(RenamePage));
        };
    }

    /// <summary>Opens Settings at the Watch folder card (from the Watch folder page).</summary>
    public void ShowWatchSettings()
    {
        RootNavigation.Navigate(typeof(SettingsPage));
        _settingsPage.ShowWatchSection();
    }

    private void TrackerStatusItem_Click(object sender, RoutedEventArgs e)
    {
        RootNavigation.Navigate(typeof(SettingsPage));
        _settingsPage.ShowTrackerSection();
    }

    private void OnLayoutChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LayoutService.Breakpoint))
        {
            ApplyBreakpoint(_layout.Breakpoint);
        }
    }

    /// <summary>
    /// Wide windows show the full navigation pane; narrower ones collapse it to an icon rail.
    /// The user can still open it with the menu button.
    /// </summary>
    private void ApplyBreakpoint(LayoutBreakpoint breakpoint)
    {
        RootNavigation.IsPaneOpen = breakpoint == LayoutBreakpoint.Wide;
    }
}
