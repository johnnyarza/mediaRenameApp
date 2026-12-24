using MediaRenamer.Core.Matching;
using MediaRenamer.Core.Metadata;

namespace MediaRenamer.Core.Tests.Matching;

public class AbsoluteEpisodesTests
{
    // Specials first, as TMDB lists them; they never count toward absolute numbers.
    private static readonly SeasonSummary[] Seasons =
    [
        new(0, "Specials", 5, null),
        new(1, "Season 1", 12, null),
        new(2, "Season 2", 10, null),
        new(3, "Season 3", 0, null),
    ];

    [Theory]
    [InlineData(1, 1, 1)]
    [InlineData(12, 1, 12)]
    [InlineData(13, 2, 1)]
    [InlineData(22, 2, 10)]
    public void Counts_through_the_regular_seasons(int absolute, int season, int episode)
    {
        Assert.Equal((season, episode), AbsoluteEpisodes.ToSeasonal(absolute, Seasons));
    }

    [Theory]
    [InlineData(23)]
    [InlineData(0)]
    public void Numbers_outside_the_list_give_null(int absolute)
    {
        Assert.Null(AbsoluteEpisodes.ToSeasonal(absolute, Seasons));
    }

    [Theory]
    [InlineData(1, 1, 1)]
    [InlineData(2, 1, 13)]
    [InlineData(2, 10, 22)]
    public void Turns_season_and_episode_back_into_absolute(int season, int episode, int absolute)
    {
        Assert.Equal(absolute, AbsoluteEpisodes.ToAbsolute(season, episode, Seasons));
    }

    [Fact]
    public void Specials_have_no_absolute_number()
    {
        Assert.Null(AbsoluteEpisodes.ToAbsolute(0, 3, Seasons));
    }
}
