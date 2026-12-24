using MediaRenamer.Core.Tracking;

namespace MediaRenamer.Core.Tests.Tracking;

public sealed class DesktopNoticeTests
{
    private static readonly DateTime At = new(2026, 12, 21, 9, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void One_notification_is_shown_as_it_is_and_opens_its_show()
    {
        var notice = DesktopNotice.For([new NotificationItem(7, At, "One Piece", "S01E03 aired today. Not in your library yet.", 12)]);

        Assert.Equal(new DesktopNotice("One Piece", "S01E03 aired today. Not in your library yet.", "series/12"), notice);
    }

    [Fact]
    public void Several_become_one_that_names_the_shows_and_opens_upcoming()
    {
        NotificationItem[] fresh =
        [
            new(9, At, "Severance", "…", 2), new(8, At, "Frieren", "…", 3), new(10, At, "Dune: Prophecy", "…", 4),
            new(11, At, "Andor", "…", 5),
        ];

        var notice = DesktopNotice.For(fresh)!;

        Assert.Equal("4 new notifications from your tracker", notice.Title);
        Assert.Equal("New episodes aired: Frieren, Severance, Dune: Prophecy and 1 more.", notice.Text);
        Assert.Equal("upcoming", notice.Page);
    }

    [Fact]
    public void Nothing_new_shows_nothing() => Assert.Null(DesktopNotice.For([]));
}
