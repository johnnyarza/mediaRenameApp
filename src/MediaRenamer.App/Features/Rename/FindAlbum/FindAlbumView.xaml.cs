namespace MediaRenamer.App.Features.Rename.FindAlbum;

public partial class FindAlbumView
{
    public FindAlbumView(FindAlbumViewModel viewModel)
    {
        DataContext = viewModel;
        InitializeComponent();

        // Search straight away with what the tags or the folder name say, and put the cursor in the album box.
        Loaded += (_, _) =>
        {
            AlbumBox.Focus();
            AlbumBox.SelectAll();
            viewModel.SearchCommand.Execute(null);
        };
        Unloaded += (_, _) => viewModel.SearchCommand.Cancel();
    }
}
