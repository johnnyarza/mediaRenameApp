using MediaRenamer.Core.Tracking;

namespace MediaRenamer.Core.Tests.Tracking;

public sealed class TrackerHealthTextTests
{
    [Theory]
    [InlineData(TrackerHealth.Unknown)]
    [InlineData(TrackerHealth.Connected)]
    public void Nothing_is_said_when_all_is_well_or_not_known_yet(TrackerHealth health)
    {
        Assert.Null(TrackerHealthText.MenuLabel(health));
        Assert.Null(TrackerHealthText.MenuToolTip(health));
        Assert.Null(TrackerHealthText.MoveNote(health));
        Assert.Null(TrackerHealthText.SettingsNote(health));
        Assert.False(TrackerHealthText.IsProblem(health));
    }

    [Theory]
    [InlineData(TrackerHealth.NotSetUp, "Tracker not set up")]
    [InlineData(TrackerHealth.KeyNeeded, "Tracker key needed")]
    [InlineData(TrackerHealth.Unreachable, "Tracker offline")]
    [InlineData(TrackerHealth.JellyfinNotConnected, "Jellyfin not connected")]
    [InlineData(TrackerHealth.TrackerOutdated, "Tracker needs updating")]
    public void Each_missing_link_has_a_menu_line_a_tooltip_and_a_move_note(TrackerHealth health, string label)
    {
        Assert.Equal(label, TrackerHealthText.MenuLabel(health));
        Assert.NotNull(TrackerHealthText.MenuToolTip(health));
        Assert.NotNull(TrackerHealthText.MoveNote(health));
        // Settings → Tracker server explains a missing server itself; every other problem gets a note there.
        Assert.Equal(health != TrackerHealth.NotSetUp, TrackerHealthText.SettingsNote(health) is not null);
    }

    [Fact]
    public void A_tracker_that_was_never_set_up_is_not_a_problem_but_one_that_stopped_working_is()
    {
        Assert.False(TrackerHealthText.IsProblem(TrackerHealth.NotSetUp));
        Assert.True(TrackerHealthText.IsProblem(TrackerHealth.KeyNeeded));
        Assert.True(TrackerHealthText.IsProblem(TrackerHealth.Unreachable));
        Assert.True(TrackerHealthText.IsProblem(TrackerHealth.JellyfinNotConnected));
        Assert.True(TrackerHealthText.IsProblem(TrackerHealth.TrackerOutdated));
    }

    [Fact]
    public void An_outdated_tracker_says_how_to_update_it()
    {
        Assert.Contains("docker compose pull", TrackerHealthText.MenuToolTip(TrackerHealth.TrackerOutdated));
    }

    [Fact]
    public void The_move_note_for_an_unreachable_tracker_says_the_move_is_caught_up_later()
    {
        Assert.Contains("next scan", TrackerHealthText.MoveNote(TrackerHealth.Unreachable));
    }
}
