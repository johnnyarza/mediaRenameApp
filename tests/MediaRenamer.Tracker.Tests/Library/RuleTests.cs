using MediaRenamer.Core.Tracking;
using MediaRenamer.Tracker.Library;

namespace MediaRenamer.Tracker.Tests.Library;

public sealed class RuleTests
{
    private static readonly DateOnly Today = new(2026, 12, 21);
    private static readonly DateTime Now = new(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(true, false, -5, EpisodeState.InLibrary)]
    [InlineData(false, false, -5, EpisodeState.NotMonitored)]
    [InlineData(false, true, -5, EpisodeState.Missing)]
    [InlineData(false, true, 0, EpisodeState.Missing)]
    [InlineData(false, true, 1, EpisodeState.Upcoming)]
    [InlineData(false, true, null, EpisodeState.Upcoming)]
    public void Episode_states(bool hasFile, bool monitored, int? airsInDays, EpisodeState expected)
    {
        var airDate = airsInDays is { } d ? Today.AddDays(d) : (DateOnly?)null;

        Assert.Equal(expected, EpisodeStateRules.Of(hasFile, monitored, airDate, Today));
    }

    [Theory]
    [InlineData("Ended", null, 29, false)]
    [InlineData("Ended", null, 30, true)]
    [InlineData("Canceled", null, 31, true)]
    [InlineData("Returning Series", null, 0.5, false)]
    [InlineData("Returning Series", null, 1, true)]
    [InlineData("Returning Series", 0, 0.25, true)]
    [InlineData("Returning Series", 3, 0.25, false)]
    public void Refresh_is_due(string status, int? nextInDays, double daysSinceRefresh, bool expected)
    {
        var next = nextInDays is { } d ? Today.AddDays(d) : (DateOnly?)null;

        Assert.Equal(expected, RefreshPolicy.IsDue(status, next, Now.AddDays(-daysSinceRefresh), Now, Today));
    }

    [Fact]
    public void A_show_never_fetched_is_due() => Assert.True(RefreshPolicy.IsDue(null, null, null, Now, Today));
}
