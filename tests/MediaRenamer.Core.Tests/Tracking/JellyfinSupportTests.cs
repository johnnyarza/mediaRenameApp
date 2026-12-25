using MediaRenamer.Core.Tracking;

namespace MediaRenamer.Core.Tests.Tracking;

public class JellyfinSupportTests
{
    [Theory]
    [InlineData("12.4.0", "Jellyfin 12.4.0: supported.")]
    [InlineData("10.11.11", "Jellyfin 10.11.11: supported.")]
    [InlineData("10.9.0", "Jellyfin 10.9.0: supported.")]
    [InlineData("10.8.13", "Jellyfin 10.8.13 is too old: the tracker needs 10.9 or newer. Update Jellyfin.")]
    [InlineData("13.0.1", "Jellyfin 13.0.1 is newer than tested (12.4): it should work.")]
    [InlineData("", null)]
    [InlineData("unstable", null)]
    public void Describes_a_version_against_the_supported_range(string version, string? expected) =>
        Assert.Equal(expected, JellyfinSupport.Describe(version));

    [Theory]
    [InlineData("10.8.13", true)]
    [InlineData("10.9.0", false)]
    [InlineData("12.4.0", false)]
    [InlineData(null, false)]
    public void Only_a_known_old_version_is_too_old(string? version, bool expected) =>
        Assert.Equal(expected, JellyfinSupport.IsTooOld(version));

    [Fact]
    public void Says_the_range_in_words() =>
        Assert.Equal("Jellyfin 10.9 or newer (tested up to 12.4)", JellyfinSupport.Range);
}
