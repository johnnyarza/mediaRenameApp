using Wpf.Ui.Abstractions.Controls;

namespace MediaRenamer.App.Features.History;

public partial class HistoryPage : INavigableView<HistoryViewModel>
{
    public HistoryPage(HistoryViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = this;
        InitializeComponent();

        // Read History again each time the screen is shown: batches are added on the Rename screen.
        Loaded += async (_, _) => await ViewModel.RefreshAsync();

        // "Show" on the folder warning, or a notification, can select a batch far down the list.
        BatchList.SelectionChanged += (_, _) =>
        {
            if (BatchList.SelectedItem is { } item)
            {
                BatchList.ScrollIntoView(item);
            }
        };
    }

    public HistoryViewModel ViewModel { get; }
}
