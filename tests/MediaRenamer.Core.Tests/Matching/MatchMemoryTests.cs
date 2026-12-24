using MediaRenamer.Core.Matching;
using MediaRenamer.Core.Tests.TestHelpers;

namespace MediaRenamer.Core.Tests.Matching;

public class MatchMemoryTests
{
    [Fact]
    public void Remembers_a_choice_by_title_across_instances()
    {
        using var temp = new TempDirectory();
        var path = Path.Combine(temp.Path, "data", "matches.json");

        new MatchMemory(path).Remember("Breaking Bad", new RememberedMatch(MatchKind.Show, 1396));

        // Another spelling of the same title finds it.
        Assert.Equal(new RememberedMatch(MatchKind.Show, 1396), new MatchMemory(path).Find("breaking.bad"));
    }

    [Fact]
    public void Unknown_titles_give_null()
    {
        using var temp = new TempDirectory();
        var memory = new MatchMemory(Path.Combine(temp.Path, "matches.json"));

        Assert.Null(memory.Find("Breaking Bad"));
        Assert.Null(memory.Find(""));
    }

    [Fact]
    public void Forgets_a_choice()
    {
        using var temp = new TempDirectory();
        var path = Path.Combine(temp.Path, "matches.json");
        var memory = new MatchMemory(path);
        memory.Remember("Dune Part Two", new RememberedMatch(MatchKind.Movie, 693134));

        memory.Forget("Dune: Part Two");

        Assert.Null(new MatchMemory(path).Find("Dune Part Two"));
    }

    [Fact]
    public void A_broken_file_is_treated_as_empty()
    {
        using var temp = new TempDirectory();
        var path = Path.Combine(temp.Path, "matches.json");
        File.WriteAllText(path, "{ not json");

        var memory = new MatchMemory(path);
        memory.Remember("Breaking Bad", new RememberedMatch(MatchKind.Show, 1396));

        Assert.Equal(1396, new MatchMemory(path).Find("Breaking Bad")?.Id);
    }
}
