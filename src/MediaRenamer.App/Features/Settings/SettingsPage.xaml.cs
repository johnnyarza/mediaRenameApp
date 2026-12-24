using System.Windows;
using System.Windows.Threading;
using Wpf.Ui.Abstractions.Controls;

namespace MediaRenamer.App.Features.Settings;

public partial class SettingsPage : INavigableView<SettingsViewModel>
{
    public SettingsPage(SettingsViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = this;
        InitializeComponent();
    }

    public SettingsViewModel ViewModel { get; }

    private void Page_Loaded(object sender, RoutedEventArgs e) => ViewModel.RefreshCacheSize();

    /// <summary>Opens the Watch folder card and scrolls to it (from the Watch folder page).</summary>
    public void ShowWatchSection()
    {
        WatchCard.IsExpanded = true;
        Dispatcher.BeginInvoke(() => WatchTitle.BringIntoView(new Rect(0, 0, 1, 400)), DispatcherPriority.Loaded);
    }

    /// <summary>Opens the Tracker server card and scrolls to it, once the page is on screen (from the menu's status line).</summary>
    public void ShowTrackerSection()
    {
        TrackerCard.IsExpanded = true;
        Dispatcher.BeginInvoke(() => TrackerTitle.BringIntoView(new Rect(0, 0, 1, 400)), DispatcherPriority.Loaded);
    }
}
