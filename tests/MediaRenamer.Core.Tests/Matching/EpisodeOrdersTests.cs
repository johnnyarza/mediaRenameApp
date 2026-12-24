using MediaRenamer.Core.Matching;
using MediaRenamer.Core.Metadata;
using MediaRenamer.Core.Planning;

namespace MediaRenamer.Core.Tests.Matching;

public class EpisodeOrdersTests
{
    /// <summary>Bleach as TheTVDB counts it: 16 seasons of the first run (here 2 episodes each), then Thousand-Year Blood War as season 17.</summary>
    private static EpisodeGroup TvdbBleach(Func<int, string>? name = null) => new("g", "TVDB Order", 7,
    [
        .. Enumerable.Range(1, 16).Select(s => new EpisodeGroupPart(name?.Invoke(s) ?? $"Season {s}", s, [(1, s * 2 - 1), (1, s * 2)])),
        new EpisodeGroupPart(name?.Invoke(17) ?? "Season 17", 17, [(2, 1), (2, 2), (2, 3)]),
    ]);

    [Fact]
    public void Reads_a_season_TMDB_lacks_in_TheTVDB_order()
    {
        var found = EpisodeOrders.Map([TvdbBleach()], new EpisodeAssignment(17, [1]));

        Assert.Equal(new EpisodeAssignment(2, [1]), found?.Assignment);
        Assert.Equal("TVDB Order", found?.Order.Name);
        Assert.Equal(new EpisodeAssignment(1, [5]), EpisodeOrders.Map([TvdbBleach()], new EpisodeAssignment(3, [1]))?.Assignment);
    }

    [Fact]
    public void Parts_named_by_arc_count_by_place_from_1_or_from_0_after_the_specials()
    {
        var arcs = TvdbBleach(s => $"Arc {(char)('A' + s)}");
        var withSpecials = arcs with { Parts = [new EpisodeGroupPart("Specials", 0, [(0, 1)]), .. arcs.Parts.Select(p => p with { Order = p.Order })] };

        Assert.Equal(new EpisodeAssignment(2, [3]), EpisodeOrders.Map([arcs], new EpisodeAssignment(17, [3]))?.Assignment);
        Assert.Equal(new EpisodeAssignment(2, [3]), EpisodeOrders.Map([withSpecials], new EpisodeAssignment(17, [3]))?.Assignment);
        Assert.Equal(new EpisodeAssignment(0, [1]), EpisodeOrders.Map([withSpecials], new EpisodeAssignment(0, [1]))?.Assignment);
    }

    [Fact]
    public void An_episode_past_the_part_or_a_double_episode_over_two_TMDB_seasons_tries_the_next_order()
    {
        var spanning = new EpisodeGroup("s", "DVD", 3, [new EpisodeGroupPart("Season 1", 1, [(1, 366), (2, 1)])]);
        var dvd = new EpisodeGroup("d", "DVD", 3, [new EpisodeGroupPart("Season 1", 1, [(1, 1), (1, 2), (1, 3), (1, 4)])]);

        Assert.Null(EpisodeOrders.Map([TvdbBleach()], new EpisodeAssignment(17, [4])));
        Assert.Null(EpisodeOrders.Map([spanning], new EpisodeAssignment(1, [1, 2])));
        Assert.Equal(new EpisodeAssignment(1, [4]), EpisodeOrders.Map([TvdbBleach(), dvd], new EpisodeAssignment(1, [4]))?.Assignment);
    }

    [Fact]
    public void Ranks_TheTVDB_order_first_and_leaves_out_absolute_and_empty_orders()
    {
        var ranked = EpisodeOrders.Ranked(
        [
            new EpisodeGroupSummary("1", "Story arcs", 5, 10, 400),
            new EpisodeGroupSummary("2", "Absolute", EpisodeGroup.AbsoluteType, 1, 416),
            new EpisodeGroupSummary("3", "Digital", 4, 2, 416),
            new EpisodeGroupSummary("4", "Seasons (TheTVDB)", 1, 17, 416),
            new EpisodeGroupSummary("5", "Empty", 7, 0, 0),
            new EpisodeGroupSummary("6", "Broadcast", 7, 17, 416),
        ]);

        Assert.Equal(["4", "6", "3", "1"], ranked.Select(g => g.Id));
    }
}
