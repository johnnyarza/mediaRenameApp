using System.Windows;

namespace MediaRenamer.App.Features.Rename.FindShow;

public partial class FindShowView
{
    public FindShowView(FindShowViewModel viewModel)
    {
        DataContext = viewModel;
        InitializeComponent();

        // Search straight away with the title read from the file names, and put the cursor in the box.
        Loaded += (_, _) =>
        {
            QueryBox.Focus();
            QueryBox.SelectAll();
            viewModel.SearchCommand.Execute(null);
        };
        Unloaded += (_, _) => viewModel.SearchCommand.Cancel();
    }
}
