using MediaRenamer.Core.Planning;

namespace MediaRenamer.Core.Tests.Planning;

public class ConflictFinderTests
{
    private static readonly Func<string, bool> NothingOnDisk = _ => false;

    [Fact]
    public void Two_files_with_the_same_new_name_both_conflict()
    {
        PlannedRename[] items =
        [
            new(@"D:\tv\bb.s01e05.repack.mkv", @"D:\tv\Breaking Bad - S01E05 - Gray Matter.mkv"),
            new(@"D:\tv\bb.s01e05.720p.mkv", @"D:\tv\breaking bad - s01e05 - gray matter.mkv"),
            new(@"D:\tv\bb.s01e06.mkv", @"D:\tv\Breaking Bad - S01E06.mkv"),
        ];

        var conflicts = ConflictFinder.Find(items, NothingOnDisk);

        Assert.Equal(new[] { 0, 1 }, conflicts.Keys.Order());
        Assert.Contains("bb.s01e05.720p.mkv", conflicts[0]);
        Assert.Contains("bb.s01e05.repack.mkv", conflicts[1]);
    }

    [Fact]
    public void An_existing_file_with_the_new_name_conflicts()
    {
        PlannedRename[] items = [new(@"D:\tv\a.mkv", @"D:\tv\Show - S01E01.mkv")];

        var conflicts = ConflictFinder.Find(items, path => path == @"D:\tv\Show - S01E01.mkv");

        Assert.Equal("A file with this name already exists in the folder.", conflicts[0]);
    }

    [Fact]
    public void A_case_only_rename_is_not_a_conflict()
    {
        PlannedRename[] items = [new(@"D:\tv\show - s01e01.mkv", @"D:\tv\Show - S01E01.mkv")];

        Assert.Empty(ConflictFinder.Find(items, _ => true));
    }

    [Fact]
    public void Swapping_two_names_is_not_a_conflict()
    {
        PlannedRename[] items =
        [
            new(@"D:\tv\Show - S01E01.mkv", @"D:\tv\Show - S01E02.mkv"),
            new(@"D:\tv\Show - S01E02.mkv", @"D:\tv\Show - S01E01.mkv"),
        ];

        Assert.Empty(ConflictFinder.Find(items, _ => true));
    }
}
