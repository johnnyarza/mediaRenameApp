using MediaRenamer.Core.Files;
using MediaRenamer.Core.Library;
using MediaRenamer.Core.Tests.TestHelpers;

namespace MediaRenamer.Core.Tests.Library;

public class EmptyFolderCleanerTests
{
    private static readonly IReadOnlySet<string> Leftovers = ExtensionList.Parse(LeftoverFiles.DefaultExtensions);

    [Fact]
    public void Deletes_a_folder_with_only_empty_folders_left()
    {
        using var temp = new TempDirectory();
        var folder = Path.Combine(temp.Path, "Show.S01.1080p");
        Directory.CreateDirectory(Path.Combine(folder, "Sample"));

        var deleted = EmptyFolderCleaner.DeleteEmpty([folder], []).Deleted;

        Assert.Single(deleted);
        Assert.False(Directory.Exists(folder));
    }

    [Fact]
    public void Keeps_a_folder_with_any_file_left()
    {
        using var temp = new TempDirectory();
        temp.CreateFile(Path.Combine("Show.S01.1080p", "Sample", "sample.mkv"));
        var folder = Path.Combine(temp.Path, "Show.S01.1080p");

        Assert.Empty(EmptyFolderCleaner.DeleteEmpty([folder], []).Deleted);
        Assert.True(Directory.Exists(folder));
    }

    [WindowsFact]
    public void Never_deletes_a_protected_folder_named_another_way()
    {
        using var temp = new TempDirectory();
        var watch = Path.Combine(temp.Path, "Torrents");
        Directory.CreateDirectory(watch);
        var otherName = Path.Combine(temp.Path, "Watch");
        using var junction = Junction.Create(otherName, watch); // Like \\nas\Downloads and \\192.168.1.50\Downloads: one folder, two names.

        var cleanup = EmptyFolderCleaner.DeleteEmpty([watch], [otherName]);

        Assert.Empty(cleanup.Deleted);
        Assert.True(Directory.Exists(watch));
    }

    [Fact]
    public void Never_deletes_a_protected_folder_or_one_holding_it()
    {
        using var temp = new TempDirectory();
        var downloads = Path.Combine(temp.Path, "Downloads");
        var library = Path.Combine(downloads, "Library");
        Directory.CreateDirectory(library);

        var cleanup = EmptyFolderCleaner.DeleteEmpty([downloads, library], [library]);

        Assert.Empty(cleanup.Deleted);
        Assert.Empty(cleanup.Left); // Protected on purpose: nothing to point out.
        Assert.True(Directory.Exists(library));
    }

    [Fact]
    public void Sets_leftovers_aside_and_removes_the_show_folder_up_to_the_library()
    {
        using var temp = new TempDirectory();
        var library = Path.Combine(temp.Path, "TV");
        var show = Path.Combine(library, "Old Name");
        var season = Path.Combine(show, "Season 01");
        temp.CreateFile(Path.Combine("TV", "Old Name", "Season 01", "season.nfo"));
        temp.CreateFile(Path.Combine("TV", "Old Name", "tvshow.nfo"));
        temp.CreateFile(Path.Combine("TV", "Old Name", "poster.jpg"));
        temp.CreateFile(Path.Combine("TV", "Other Show", "show.mkv"));
        var setAside = new List<(string Folder, IReadOnlyList<string> Files)>();

        var deleted = EmptyFolderCleaner.DeleteEmpty([season], [], [library], Leftovers, (folder, files) =>
        {
            setAside.Add((folder, files));
            return true;
        }).Deleted;

        Assert.Equal([season, show], deleted);
        Assert.Equal(3, setAside.Sum(s => s.Files.Count));
        Assert.All(setAside, s => Assert.Equal(library, s.Folder));
        Assert.True(Directory.Exists(Path.Combine(library, "Other Show")));
    }

    [Fact]
    public void Keeps_leftovers_next_to_a_video_or_when_they_cannot_be_set_aside()
    {
        using var temp = new TempDirectory();
        var withVideo = Path.Combine(temp.Path, "A");
        var stuck = Path.Combine(temp.Path, "B");
        temp.CreateFile(Path.Combine("A", "tvshow.nfo"));
        temp.CreateFile(Path.Combine("A", "extra.mkv"));
        temp.CreateFile(Path.Combine("B", "tvshow.nfo"));

        var cleanup = EmptyFolderCleaner.DeleteEmpty([withVideo, stuck], [], [], Leftovers, (_, _) => false);

        Assert.Empty(cleanup.Deleted);
        Assert.Equal(
            [(withVideo, LeftFolderReason.StillHasFiles), (stuck, LeftFolderReason.LeftoversNotSetAside)],
            cleanup.Left.Select(l => (l.Folder, l.Reason)).OrderBy(l => l.Folder));
        Assert.True(Directory.Exists(withVideo));
        Assert.True(Directory.Exists(stuck));
    }

    [Theory]
    [InlineData("tvshow.nfo", true)]
    [InlineData("fanart.JPG", true)]
    [InlineData("Thumbs.db", true)]
    [InlineData("Castlevania - 2x01 - War Council-320-10.bif", true)]
    [InlineData("RARBG.txt", true)]
    [InlineData("Show - S01E01.mkv", false)]
    [InlineData("Show - S01E01.en.srt", false)]
    public void Knows_what_a_leftover_is(string name, bool expected) =>
        Assert.Equal(expected, LeftoverFiles.IsLeftover(Path.Combine("C:\\TV", name), Leftovers));

    [Fact]
    public void Removes_a_folder_jellyfin_made_again_with_only_nfo_files()
    {
        using var temp = new TempDirectory();
        var library = Path.Combine(temp.Path, "Animes");
        var old = Path.Combine(library, "Old Name");
        temp.CreateFile(Path.Combine("Animes", "Old Name", "tvshow.nfo"));
        temp.CreateFile(Path.Combine("Animes", "Old Name", "Season 1", "Old Name S01E01.nfo"));

        var cleanup = EmptyFolderCleaner.DeleteEmpty([old], [], [library], Leftovers, (_, _) => true, ExtensionList.Parse(".mkv .mp4"));

        Assert.Equal([old], cleanup.Deleted);
        Assert.False(Directory.Exists(old));
        Assert.True(Directory.Exists(library));
    }

    [Theory]
    [InlineData("Episode 01.mkv")]
    [InlineData("Episode 01.en.srt")]
    [InlineData("Theme.flac")]
    [InlineData("Episode 01.strange")] // A video type added in Settings.
    public void Never_removes_a_folder_with_a_media_file_even_when_listed_as_leftover(string name)
    {
        using var temp = new TempDirectory();
        temp.CreateFile(Path.Combine("Old Name", "tvshow.nfo"));
        temp.CreateFile(Path.Combine("Old Name", "Season 1", name));
        var folder = Path.Combine(temp.Path, "Old Name");
        var everything = ExtensionList.Parse(".nfo .mkv .srt .flac .strange");
        var setAside = new List<string>();

        var cleanup = EmptyFolderCleaner.DeleteEmpty([folder], [], [], everything, (_, files) =>
        {
            setAside.AddRange(files);
            return true;
        }, ExtensionList.Parse(".strange"));

        Assert.Empty(cleanup.Deleted);
        Assert.Empty(setAside);
        Assert.True(File.Exists(Path.Combine(folder, "Season 1", name)));
        Assert.Equal(LeftFolderReason.StillHasFiles, Assert.Single(cleanup.Left).Reason);
    }

    [Fact]
    public void Never_deletes_a_drive_root()
    {
        var root = Path.GetPathRoot(Path.GetTempPath())!;

        Assert.Empty(EmptyFolderCleaner.DeleteEmpty([root], []).Deleted);
    }

    [Fact]
    public void Says_which_files_keep_a_source_folder()
    {
        using var temp = new TempDirectory();
        temp.CreateFile(Path.Combine("Show.S01.1080p", "Sample", "sample.mkv"));
        temp.CreateFile(Path.Combine("Show.S01.1080p", "readme.txt"));
        var folder = Path.Combine(temp.Path, "Show.S01.1080p");

        var left = Assert.Single(EmptyFolderCleaner.DeleteEmpty([folder], []).Left);

        Assert.Equal(LeftFolderReason.StillHasFiles, left.Reason);
        Assert.False(left.IsProblem);
        Assert.Equal(2, left.FileCount);
        Assert.Equal([Path.Combine("Sample", "sample.mkv"), "readme.txt"], left.Examples!.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Warns_when_a_file_in_use_stops_the_delete()
    {
        using var temp = new TempDirectory();
        var folder = Path.Combine(temp.Path, "Show.S01.1080p");
        var nfo = Path.Combine(folder, "tvshow.nfo");
        temp.CreateFile(Path.Combine("Show.S01.1080p", "tvshow.nfo"));

        // While the leftover is set aside, another program opens a new file in the folder and holds it.
        FileStream? open = null;
        try
        {
            var cleanup = EmptyFolderCleaner.DeleteEmpty([folder], [], [], Leftovers, (_, _) =>
            {
                Directory.CreateDirectory(Path.Combine(folder, "Sub"));
                open = new FileStream(Path.Combine(folder, "Sub", "lock.tmp"), FileMode.Create, FileAccess.ReadWrite, FileShare.None);
                File.Move(nfo, Path.Combine(temp.Path, "tvshow.nfo"));
                return true;
            });

            var left = Assert.Single(cleanup.Left);
            Assert.Equal(LeftFolderReason.InUse, left.Reason);
            Assert.True(left.IsProblem);
            Assert.True(Directory.Exists(folder));
        }
        finally
        {
            open?.Dispose();
        }
    }
}
