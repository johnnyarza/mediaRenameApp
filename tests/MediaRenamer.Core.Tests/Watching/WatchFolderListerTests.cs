using MediaRenamer.Core.Watching;

namespace MediaRenamer.Core.Tests.Watching;

public sealed class WatchFolderListerTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "mr-tests", Guid.NewGuid().ToString("N"));

    public WatchFolderListerTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Lists_videos_and_music_and_music_still_downloading()
    {
        foreach (var name in new[] { "Show.S01E01.mkv", "Show.S01E02.mkv.!qB", @"Album\01.flac", @"Album\02.flac.!qB", @"Album\03.mp3.part", @"Album\cover.jpg", "notes.txt" })
        {
            var path = Path.Combine(_folder, name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "x");
        }

        var listed = WatchFolderLister.List(_folder, new HashSet<string>([".mkv"], StringComparer.OrdinalIgnoreCase), new HashSet<string>([".flac", ".mp3"], StringComparer.OrdinalIgnoreCase));

        Assert.Equal(
            [(@"Album\01.flac", true, false), (@"Album\02.flac.!qB", true, true), (@"Album\03.mp3.part", true, true), ("Show.S01E01.mkv", false, false)],
            listed.Select(f => (Path.GetRelativePath(_folder, f.Path), f.IsMusic, f.IsUnfinished)).OrderBy(f => f.Item1, StringComparer.Ordinal));
    }
}
