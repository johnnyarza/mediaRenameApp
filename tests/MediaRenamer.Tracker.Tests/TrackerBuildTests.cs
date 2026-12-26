namespace MediaRenamer.Tracker.Tests;

public sealed class TrackerBuildTests
{
    [Theory]
    [InlineData("0.1.0+f3c442ab2cf4eccc5c0822619b1cb92595f4cd82", "0.1.0 (f3c442a)")]
    [InlineData("0.1.0+abc", "0.1.0 (abc)")]
    [InlineData("0.1.0", "0.1.0")]
    [InlineData("0.1.0+", "0.1.0")]
    [InlineData(null, "0.0.0")]
    public void The_version_shows_the_commit_it_was_built_from_when_known(string? informational, string expected)
    {
        Assert.Equal(expected, TrackerBuild.Describe(informational));
    }
}
