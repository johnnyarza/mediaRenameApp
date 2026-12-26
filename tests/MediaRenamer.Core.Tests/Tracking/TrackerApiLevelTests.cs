using System.Text.Json;
using MediaRenamer.Core.Tracking;

namespace MediaRenamer.Core.Tests.Tracking;

public sealed class TrackerApiLevelTests
{
    [Fact]
    public void A_tracker_at_the_required_level_or_newer_is_fine()
    {
        Assert.False(TrackerApiLevel.IsOutdated(TrackerApiLevel.Required));
        Assert.False(TrackerApiLevel.IsOutdated(TrackerApiLevel.Required + 1));
        Assert.True(TrackerApiLevel.IsOutdated(TrackerApiLevel.Required - 1));
    }

    [Fact]
    public void The_app_never_requires_more_than_its_own_level()
    {
        Assert.True(TrackerApiLevel.Required <= TrackerApiLevel.Current);
    }

    [Fact]
    public void A_status_from_a_tracker_built_before_levels_reads_as_level_0_and_outdated()
    {
        const string old = """{"version":"0.1.0","tmdbConfigured":true,"libraryRoots":[]}""";

        var status = JsonSerializer.Deserialize<StatusResponse>(old, JsonSerializerOptions.Web);

        Assert.NotNull(status);
        Assert.Equal(0, status.ApiLevel);
        Assert.True(TrackerApiLevel.IsOutdated(status.ApiLevel));
    }
}
