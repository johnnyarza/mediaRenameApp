namespace MediaRenamer.App.Features.Rename.Move;

public partial class MoveToLibraryView
{
    public MoveToLibraryView(MoveToLibraryViewModel viewModel)
    {
        DataContext = viewModel;
        InitializeComponent();
    }
}
