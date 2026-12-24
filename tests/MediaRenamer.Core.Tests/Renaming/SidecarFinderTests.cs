using MediaRenamer.Core.Files;
using MediaRenamer.Core.Renaming;
using MediaRenamer.Core.Tests.TestHelpers;

namespace MediaRenamer.Core.Tests.Renaming;

public class SidecarFinderTests
{
    private static readonly IReadOnlySet<string> Sidecars = ExtensionList.Parse(".srt .ass .ssa .sub .idx .nfo");
    private static readonly IReadOnlySet<string> Videos = ExtensionList.Parse(".mkv .mp4");

    [Fact]
    public void Finds_subtitles_and_nfo_with_their_language_suffix()
    {
        using var temp = new TempDirectory();
        var video = temp.CreateFile("Show.S01E01.mkv");
        temp.CreateFile("Show.S01E01.srt");
        temp.CreateFile("Show.S01E01.en.srt");
        temp.CreateFile("Show.S01E01.pt-BR.forced.ass");
        temp.CreateFile("Show.S01E01.nfo");
        temp.CreateFile("Show.S01E02.srt");
        temp.CreateFile("Show.S01E01.txt");

        var found = SidecarFinder.FindAll([video], Sidecars, Videos)[video];

        Assert.Equal(new[] { ".en.srt", ".nfo", ".pt-BR.forced.ass", ".srt" }, found.Select(s => s.Suffix));
    }

    [Fact]
    public void A_sidecar_belongs_to_the_video_with_the_longest_matching_name()
    {
        using var temp = new TempDirectory();
        var v1 = temp.CreateFile("Show - 01.mkv");
        temp.CreateFile("Show - 01.v2.mkv"); // Not in the batch, but its subtitles aren't Show - 01's.
        temp.CreateFile("Show - 01.en.srt");
        temp.CreateFile("Show - 01.v2.en.srt");

        var found = SidecarFinder.FindAll([v1], Sidecars, Videos)[v1];

        Assert.Equal(".en.srt", Assert.Single(found).Suffix);
    }

    [Fact]
    public void Names_match_ignoring_case()
    {
        using var temp = new TempDirectory();
        var video = temp.CreateFile("show.s01e01.mkv");
        temp.CreateFile("SHOW.S01E01.EN.SRT");

        var found = SidecarFinder.FindAll([video], Sidecars, Videos)[video];

        Assert.Equal(".EN.SRT", Assert.Single(found).Suffix);
    }

    [Fact]
    public void Every_video_gets_an_entry_even_without_sidecars()
    {
        using var temp = new TempDirectory();
        var a = temp.CreateFile("a.mkv");
        var b = temp.CreateFile(Path.Combine("sub", "b.mkv"));
        temp.CreateFile(Path.Combine("sub", "b.srt"));

        var found = SidecarFinder.FindAll([a, b], Sidecars, Videos);

        Assert.Empty(found[a]);
        Assert.Single(found[b]);
    }

    [Fact]
    public void The_target_keeps_the_suffix_next_to_the_new_video_name()
    {
        var folder = Path.Combine(Path.GetTempPath(), "tv");
        var sidecar = new SidecarFile(Path.Combine(folder, "show.s01e01.en.forced.srt"), ".en.forced.srt");

        var target = sidecar.TargetFor(Path.Combine(folder, "Show - S01E01 - Pilot.mkv"));

        Assert.Equal(Path.Combine(folder, "Show - S01E01 - Pilot.en.forced.srt"), target);
    }
}
