namespace MediaRenamer.App.Features.Rename.EditEpisode;

public partial class EditEpisodeView
{
    public EditEpisodeView(EditEpisodeViewModel viewModel)
    {
        DataContext = viewModel;
        InitializeComponent();
        Unloaded += (_, _) => viewModel.Close();
    }
}
