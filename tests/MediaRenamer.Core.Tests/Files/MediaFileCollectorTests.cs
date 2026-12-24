using MediaRenamer.Core.Files;
using MediaRenamer.Core.Tests.TestHelpers;

namespace MediaRenamer.Core.Tests.Files;

public class MediaFileCollectorTests
{
    [Fact]
    public void Keeps_only_video_files_from_a_folder()
    {
        using var temp = new TempDirectory();
        var episode = temp.CreateFile("Show.S01E01.mkv");
        temp.CreateFile("Show.S01E01.en.srt");
        temp.CreateFile("readme.txt");

        var files = MediaFileCollector.Collect([temp.Path], includeSubfolders: false);

        Assert.Equal(new[] { episode }, files);
    }

    [Fact]
    public void Looks_in_subfolders_only_when_asked()
    {
        using var temp = new TempDirectory();
        var top = temp.CreateFile("a.mp4");
        var nested = temp.CreateFile(Path.Combine("Season 01", "b.mkv"));

        Assert.Equal(new[] { top }, MediaFileCollector.Collect([temp.Path], includeSubfolders: false));
        Assert.Equal(new[] { top, nested }, MediaFileCollector.Collect([temp.Path], includeSubfolders: true));
    }

    [Fact]
    public void Extension_check_ignores_case()
    {
        using var temp = new TempDirectory();
        var file = temp.CreateFile("EPISODE.MKV");

        Assert.Equal(new[] { file }, MediaFileCollector.Collect([file], includeSubfolders: false));
    }

    [Fact]
    public void Removes_duplicates_when_a_file_and_its_folder_are_both_added()
    {
        using var temp = new TempDirectory();
        var file = temp.CreateFile("a.mkv");

        var files = MediaFileCollector.Collect([file, temp.Path, file], includeSubfolders: true);

        Assert.Equal(new[] { file }, files);
    }

    [Fact]
    public void Skips_paths_that_do_not_exist()
    {
        using var temp = new TempDirectory();

        var files = MediaFileCollector.Collect([Path.Combine(temp.Path, "nope"), Path.Combine(temp.Path, "x.mkv")], includeSubfolders: true);

        Assert.Empty(files);
    }

    [Fact]
    public void Skips_hidden_files()
    {
        using var temp = new TempDirectory();
        var visible = temp.CreateFile("a.mkv");
        var hidden = temp.CreateFile("b.mkv");
        File.SetAttributes(hidden, FileAttributes.Hidden);

        Assert.Equal(new[] { visible }, MediaFileCollector.Collect([temp.Path], includeSubfolders: false));
    }

    [Fact]
    public void Uses_custom_extensions_when_given()
    {
        using var temp = new TempDirectory();
        temp.CreateFile("a.mkv");
        var webm = temp.CreateFile("b.webm");
        var extensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".webm" };

        Assert.Equal(new[] { webm }, MediaFileCollector.Collect([temp.Path], includeSubfolders: false, extensions));
    }
}
