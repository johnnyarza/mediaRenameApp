using MediaRenamer.Core.Tracking;
using MediaRenamer.Tracker.Library;
using MediaRenamer.Tracker.Web;

namespace MediaRenamer.Tracker.Tests.Web;

public sealed class WebTextTests
{
    private static readonly DateOnly Today = new(2026, 12, 21);

    [Theory]
    [InlineData(0, "Today")]
    [InlineData(1, "Tomorrow")]
    [InlineData(-1, "Yesterday")]
    [InlineData(5, "Sat 26 Dec")]
    [InlineData(19, "Sat 9 Jan")]
    [InlineData(400, "25 Jan 2028")]
    public void Air_dates_read_the_way_people_say_them(int days, string expected) =>
        Assert.Equal(expected, AirDateText.Format(Today.AddDays(days), Today));

    [Fact]
    public void Upcoming_episodes_say_how_far_off_they_are()
    {
        Assert.Equal("In 20 days", AirDateText.Until(Today.AddDays(20), Today));
        Assert.Equal("Tomorrow", AirDateText.Until(Today.AddDays(1), Today));
        Assert.Equal("Upcoming", AirDateText.Until(null, Today));
        Assert.Equal("Not announced", AirDateText.Format(null, Today));
    }

    [Fact]
    public void Upcoming_days_have_a_date_and_a_distance()
    {
        Assert.Equal("Tomorrow · Tue 22 Dec", AirDateText.DayHeading(Today.AddDays(1), Today));
        Assert.Equal("Sun 3 Jan · in 13 days", AirDateText.DayHeading(Today.AddDays(13), Today));
        Assert.Equal("Date not announced", AirDateText.DayHeading(null, Today));
    }

    [Fact]
    public void Unmonitoring_says_what_stops_counting_as_missing()
    {
        Assert.Equal("S05E01 isn't monitored: it doesn't count as missing.", ToastText.EpisodesMonitored("S05E01", 1, false).Text);
        Assert.Equal("4 episodes of Breaking Bad are monitored again.", ToastText.EpisodesMonitored("Breaking Bad", 4, true).Text);
    }

    [Theory]
    [InlineData("/series/3", "/series/3")]
    [InlineData("/", "/")]
    [InlineData("//evil.example", "/")]
    [InlineData("/\\evil.example", "/")]
    [InlineData("https://evil.example", "/")]
    [InlineData(null, "/")]
    public void Sign_in_only_returns_to_pages_on_this_site(string? returnUrl, string expected) =>
        Assert.Equal(expected, WebAuth.SafeReturnUrl(returnUrl));

    [Fact]
    public void A_show_card_shows_what_matters_most()
    {
        var missing = LibraryCard.Of(Show("One Piece", missing: 3, next: Today.AddDays(5)), Today);
        var next = LibraryCard.Of(Show("Frieren", missing: 0, next: Today.AddDays(19)), Today);
        var complete = LibraryCard.Of(Show("Dark", missing: 0, next: null, status: "Ended", watched: 26), Today);

        Assert.Equal(("3 missing", BadgeTone.Danger), (missing.Badge, missing.BadgeTone));
        Assert.Equal(("Next: Sat 9 Jan", BadgeTone.Info), (next.Badge, next.BadgeTone));
        Assert.Equal(("Complete", BadgeTone.Success), (complete.Badge, complete.BadgeTone));
        Assert.Equal("2020 · TV · Airing", missing.Info);
        Assert.Equal("20 of 26 watched", missing.WatchedText);
        Assert.Equal(77, missing.WatchedPercent);
        Assert.True(complete.Watched);
        Assert.False(complete.NotFinished);
    }

    [Fact]
    public void Toasts_say_whether_jellyfin_got_the_tick()
    {
        Assert.Equal(("S01E02 marked watched in Jellyfin.", BadgeTone.Success),
            ToastText.Watched(new WatchedResult(1, 0), true, "S01E02"));
        Assert.Equal(("Season 1: 8 episodes marked unwatched in Jellyfin.", BadgeTone.Success),
            ToastText.Watched(new WatchedResult(8, 0), false, "Season 1"));
        Assert.Equal(BadgeTone.Warning, ToastText.Watched(new WatchedResult(1, 1), true, "Dune").Tone);
        Assert.StartsWith("Season 2: nothing to mark.", ToastText.Watched(new WatchedResult(0, 0), true, "Season 2").Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Filters_and_sorts_the_library()
    {
        LibraryCard[] cards =
        [
            LibraryCard.Of(Show("Severance", missing: 0, next: Today.AddDays(30)), Today),
            LibraryCard.Of(Show("Frieren", missing: 0, next: Today.AddDays(2), library: "Anime"), Today),
            LibraryCard.Of(Show("Breaking Bad", missing: 4, next: null, status: "Ended"), Today),
            LibraryCard.Of(new MovieItem(1, "Dune", 2021, 438631, "Dune (2021)", 1, null, Watched: false)),
        ];

        Assert.Equal(["Breaking Bad", "Dune", "Frieren", "Severance"], Titles(new LibraryFilter()));
        Assert.Equal(["Frieren"], Titles(new LibraryFilter(Kind: "Anime")));
        Assert.Equal(["Dune"], Titles(new LibraryFilter(Kind: "Movie")));
        Assert.Equal(["Breaking Bad"], Titles(new LibraryFilter(HasMissing: true)));
        Assert.Equal(["Frieren", "Severance"], Titles(new LibraryFilter(Airing: true)));
        Assert.Equal(["Frieren", "Severance", "Breaking Bad", "Dune"], Titles(new LibraryFilter(Sort: LibrarySort.NextEpisode)));
        Assert.Equal(["Severance"], Titles(new LibraryFilter(Search: "  sev ")));

        string[] Titles(LibraryFilter filter) => [.. filter.Apply(cards).Select(c => c.Title)];
    }

    [Fact]
    public void What_was_added_by_hand_counts_aired_episodes_and_says_it_has_no_files()
    {
        var show = LibraryCard.Of(new SeriesSummary(1, "Angel", 1999, 2426, "Tv", null, "Ended", null, InLibrary: 0, Missing: 0, Upcoming: 0,
            Problem: null, Watched: 5, Aired: 20, AddedByHand: true), Today);
        var movie = LibraryCard.Of(new MovieItem(2, "Inception", 2010, 27205, null, 0, null, Watched: false, AddedByHand: true));
        var scanned = LibraryCard.Of(Show("Severance", missing: 0, next: null), Today);

        Assert.Equal((LibraryCard.NotInLibrary, "5 of 20 watched", 25, true), (show.Badge, show.WatchedText, show.WatchedPercent, show.NotFinished));
        Assert.Equal((LibraryCard.NotInLibrary, "Not watched · not in the library"), (movie.Badge, movie.WatchedText));
        Assert.Equal(["Angel", "Inception"], new LibraryFilter(AddedByHand: true).Apply([show, movie, scanned]).Select(c => c.Title));
    }

    [Theory]
    [InlineData("Angel 1999", "Angel", 1999)]
    [InlineData(" Angel (1999) ", "Angel", 1999)]
    [InlineData("Blade Runner 2049", "Blade Runner 2049", null)]
    [InlineData("1917", "1917", null)]
    [InlineData("Severance", "Severance", null)]
    public void The_add_search_takes_a_year_at_the_end(string text, string title, int? year) =>
        Assert.Equal((title, year), AddSearch.Parse(text, latestYear: 2030));

    [Fact]
    public void The_calendar_shows_whole_weeks_from_monday()
    {
        var december = CalendarMonth.Parse("2026-12", Today);
        var weeks = december.Weeks().ToList();

        Assert.Equal((new DateOnly(2026, 11, 30), new DateOnly(2027, 1, 3)), december.Shown); // 1 December 2026 is a Tuesday.
        Assert.Equal(5, weeks.Count);
        Assert.All(weeks, w => Assert.Equal(DayOfWeek.Monday, w[0].DayOfWeek));
        Assert.Equal(("December 2026", "2027-01", "2026-11"), (december.Title, december.Next.Key, december.Previous.Key));
        Assert.Equal(CalendarMonth.Of(Today), CalendarMonth.Parse("nonsense", Today));
    }

    private static SeriesSummary Show(string title, int missing, DateOnly? next, string status = "Returning Series", string library = "Tv", int watched = 20) =>
        new(1, title, 2020, 1, library, title, status, next, InLibrary: 26, Missing: missing, Upcoming: next is null ? 0 : 1, Problem: null, Watched: watched);
}
