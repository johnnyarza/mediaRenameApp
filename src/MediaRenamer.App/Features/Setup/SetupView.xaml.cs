namespace MediaRenamer.App.Features.Setup;

public partial class SetupView
{
    public SetupView(SetupViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
    }

    public SetupViewModel ViewModel { get; }
}
