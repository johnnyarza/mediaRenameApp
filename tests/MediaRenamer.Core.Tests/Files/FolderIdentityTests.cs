using MediaRenamer.Core.Files;
using MediaRenamer.Core.Tests.TestHelpers;

namespace MediaRenamer.Core.Tests.Files;

public class FolderIdentityTests
{
    [Theory]
    [InlineData(@"C:\dl\Torrents\a.mkv", @"C:\dl\Torrents", true)]
    [InlineData(@"C:\dl\Torrents", @"C:\dl\Torrents\", true)]
    [InlineData(@"C:\dl\Torrents2\a.mkv", @"C:\dl\Torrents", false)]
    [InlineData(@"C:\dl\a.mkv", "", false)]
    public void Matches_by_the_text_first(string path, string folder, bool expected) =>
        Assert.Equal(expected, FolderIdentity.IsSameOrInside(path, folder));

    [WindowsFact]
    public void Matches_a_folder_named_another_way()
    {
        using var temp = new TempDirectory();
        var real = Path.Combine(temp.Path, "Torrents");
        Directory.CreateDirectory(Path.Combine(real, "Show.S01"));
        var otherName = Path.Combine(temp.Path, "Watch");
        using var junction = Junction.Create(otherName, real);

        Assert.True(FolderIdentity.IsSameOrInside(Path.Combine(real, "Show.S01"), otherName));
        Assert.True(FolderIdentity.IsSameOrInside(Path.Combine(otherName, "Show.S01"), real));
        Assert.False(FolderIdentity.IsSameOrInside(temp.Path, otherName));
        Assert.True(FolderIdentity.IsSame(real, otherName + Path.DirectorySeparatorChar));
        Assert.False(FolderIdentity.IsSame(Path.Combine(real, "Show.S01"), otherName));
    }

    [Fact]
    public void A_folder_that_is_not_there_has_no_id() =>
        Assert.Null(FolderIdentity.IdOf(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))));
}
