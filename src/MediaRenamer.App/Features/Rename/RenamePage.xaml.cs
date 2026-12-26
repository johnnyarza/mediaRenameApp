using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using Wpf.Ui.Abstractions.Controls;

namespace MediaRenamer.App.Features.Rename;

/// <summary>
/// The rename workspace. Code here only routes view events (drag and drop, the right-click menu, keys)
/// to the view model.
/// </summary>
public partial class RenamePage : INavigableView<RenameViewModel>
{
    public RenamePage(RenameViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = this;
        InitializeComponent();
        Title = viewModel.PageTitle;
        Loaded += (_, _) => ViewModel.IsShown = true;
        viewModel.RevealRequested += (_, row) => Reveal(row);
        Unloaded += (_, _) => ViewModel.IsShown = false;
    }

    public RenameViewModel ViewModel { get; }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = ViewModel.IsManualList && e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private async void OnDrop(object sender, DragEventArgs e)
    {
        if (ViewModel.IsManualList && e.Data.GetData(DataFormats.FileDrop) is string[] paths)
        {
            await ViewModel.AddPathsAsync(paths);
        }
    }

    /// <summary>Scrolls to a row once its group has opened, and moves the keyboard focus to it.</summary>
    private void Reveal(RenameRow row) =>
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            FileList.ScrollIntoView(row);
            (FileList.ItemContainerGenerator.ContainerFromItem(row) as UIElement)?.Focus();
        });

    private void WatchSettings_Click(object sender, RoutedEventArgs e) => (Window.GetWindow(this) as Shell.MainWindow)?.ShowWatchSettings();

    /// <summary>Clicking a group header shows that group in the side panel.</summary>
    private void GroupHeader_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        // The header's DataContext is the view's group; its Name is the RenameGroup the rows were grouped by.
        if (sender is FrameworkElement { DataContext: CollectionViewGroup { Name: RenameGroup group } })
        {
            ViewModel.SelectedGroup = group;
        }
    }

    /// <summary>F2 edits the episode, Del excludes or includes the file, Ctrl+C copies the new name.</summary>
    private void FileList_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var row = ViewModel.SelectedRow;
        if (row is null)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.F2:
                ViewModel.EditEpisodeCommand.Execute(row);
                e.Handled = true;
                break;
            case Key.Delete:
                ViewModel.ToggleIncludeCommand.Execute(row);
                e.Handled = true;
                break;
            case Key.C when Keyboard.Modifiers == ModifierKeys.Control:
                ViewModel.CopyNewNameCommand.Execute(row);
                e.Handled = true;
                break;
        }
    }

    private void EditEpisode_Click(object sender, RoutedEventArgs e) => ViewModel.EditEpisodeCommand.Execute(RowOf(sender));

    private void OpenFolder_Click(object sender, RoutedEventArgs e) => ViewModel.OpenContainingFolderCommand.Execute(RowOf(sender));

    private void Play_Click(object sender, RoutedEventArgs e) => ViewModel.PlayFileCommand.Execute(RowOf(sender));

    private void CopyName_Click(object sender, RoutedEventArgs e) => ViewModel.CopyNewNameCommand.Execute(RowOf(sender));

    private void ToggleInclude_Click(object sender, RoutedEventArgs e) => ViewModel.ToggleIncludeCommand.Execute(RowOf(sender));

    /// <summary>The row a context-menu item belongs to: menu items inherit the row's DataContext.</summary>
    private static RenameRow? RowOf(object sender) => (sender as FrameworkElement)?.DataContext as RenameRow;
}
