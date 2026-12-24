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
    }

    public HistoryViewModel ViewModel { get; }
}
