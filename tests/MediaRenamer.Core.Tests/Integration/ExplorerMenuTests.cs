using MediaRenamer.Core.Integration;

namespace MediaRenamer.Core.Tests.Integration;

public class ExplorerMenuTests
{
    private const string Exe = @"C:\Tools\Media Renamer\MediaRenamer.App.exe";

    [Fact]
    public void Adds_the_entry_to_folders_and_to_the_space_inside_a_folder()
    {
        var keys = ExplorerMenu.Keys(Exe, []);

        Assert.Equal(
            [
                new ExplorerMenuKey(@"Directory\shell\MediaRenamer", $"\"{Exe}\" \"%1\""),
                new ExplorerMenuKey(@"Directory\Background\shell\MediaRenamer", $"\"{Exe}\" \"%V\""),
            ],
            keys);
    }

    [Fact]
    public void Adds_one_entry_per_video_type_whatever_app_opens_it()
    {
        var keys = ExplorerMenu.Keys(Exe, [".mkv", ".MP4", ".mkv", ".ts"]).Skip(2).ToList();

        Assert.Equal(
            [@"SystemFileAssociations\.mkv\shell\MediaRenamer", @"SystemFileAssociations\.mp4\shell\MediaRenamer", @"SystemFileAssociations\.ts\shell\MediaRenamer"],
            keys.Select(k => k.Path));
        Assert.All(keys, k => Assert.Equal($"\"{Exe}\" \"%1\"", k.Command));
    }

    [Theory]
    [InlineData(@".mkv\..\..\Directory")]
    [InlineData("mkv")]
    [InlineData(".")]
    [InlineData(".m k")]
    public void Skips_anything_that_is_not_a_plain_extension(string extension) =>
        Assert.Equal(2, ExplorerMenu.Keys(Exe, [extension]).Count);

    [Fact]
    public void Uses_the_apps_own_icon() => Assert.Equal($"{Exe},0", ExplorerMenu.IconFor(Exe));
}
