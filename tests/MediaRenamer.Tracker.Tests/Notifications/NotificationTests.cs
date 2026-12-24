using System.Net;
using MediaRenamer.Core.Library;
using MediaRenamer.Tracker.Data;
using MediaRenamer.Tracker.Library;
using MediaRenamer.Tracker.Notifications;
using MediaRenamer.Tracker.Tests.Library;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using static MediaRenamer.Tracker.Tests.Library.LibraryTestBed;

namespace MediaRenamer.Tracker.Tests.Notifications;

public sealed class NotificationTests : IDisposable
{
    private readonly LibraryTestBed _bed = new();
    private readonly FakeNtfy _ntfy = new();

    [Fact]
    public async Task An_episode_that_aired_and_isnt_in_the_library_is_notified_once()
    {
        _bed.Tmdb.AddShow(37854, "One Piece", 1999, "Returning Series", Day(7), (1, [Day(-30), Day(-3), Day(0), Day(7)]));
        _bed.AddFile(LibraryKind.Anime, "One Piece (1999) [tmdbid-37854]/Season 01/One Piece - S01E01.mkv");
        await _bed.UpdateAsync();

        var first = await PlanAsync();
        var second = await PlanAsync();

        // E02 aired three days ago (too old), E04 hasn't aired, E01 is in the library: only E03.
        var made = Assert.Single(first);
        Assert.Equal(("One Piece", "S01E03 aired today. Not in your library yet."), (made.Title, made.Body));
        Assert.Empty(second);
    }

    [Fact]
    public async Task Episodes_of_one_show_on_one_day_make_one_notification()
    {
        _bed.Tmdb.AddShow(95396, "Severance", 2022, "Returning Series", null, (2, [Day(-1), Day(-1), Day(-1)]));
        _bed.AddFile(LibraryKind.Tv, "Severance (2022) [tmdbid-95396]/Season 02/Severance - S02E01.mkv");
        await _bed.UpdateAsync();

        var made = Assert.Single(await PlanAsync());

        Assert.Equal("2 episodes aired yesterday: S02E02, S02E03. Not in your library yet.", made.Body);
    }

    [Fact]
    public async Task A_show_added_by_hand_says_it_aired_without_asking_for_files()
    {
        _bed.Tmdb.AddShow(95396, "Severance", 2022, "Returning Series", null, (1, [Day(0)]));
        using (var db = _bed.NewDb())
        {
            var worker = new LibraryWorker(null!, new TrackerSchedule(Options.Create(_bed.Options)), NullLogger<LibraryWorker>.Instance);
            await new LibraryEdits(db, _bed.WatchSync(db), worker, _bed.Time).AddShowAsync(95396, LibraryKind.Tv, "Severance", 2022, null, default);
        }

        await _bed.UpdateAsync();

        Assert.Equal("S01E01 aired today.", Assert.Single(await PlanAsync()).Body);
    }

    [Fact]
    public async Task Notifications_reach_ntfy_with_a_link_and_wait_while_it_is_down()
    {
        _bed.Tmdb.AddShow(95396, "Severance", 2022, "Returning Series", null, (1, [Day(-30), Day(0)]));
        _bed.AddFile(LibraryKind.Tv, "Severance (2022) [tmdbid-95396]/Season 01/Severance - S01E01.mkv");
        await _bed.UpdateAsync();
        using (var db = _bed.NewDb())
        {
            await new NtfySettingsStore(db).SaveAsync(new NtfySettings(true, "192.168.1.50:8090", "media", "http://tracker:8085/"), default);
        }

        _ntfy.Status = HttpStatusCode.ServiceUnavailable;
        await RunAsync();
        _ntfy.Status = HttpStatusCode.OK;
        await RunAsync();
        await RunAsync();

        Assert.Equal(2, _ntfy.Requests.Count); // Refused once, then delivered once.
        var (address, json) = _ntfy.Requests[^1];
        Assert.Equal("http://192.168.1.50:8090/", address);
        Assert.Contains("\"topic\":\"media\"", json, StringComparison.Ordinal);
        Assert.Contains("\"title\":\"Severance\"", json, StringComparison.Ordinal);
        Assert.Matches("\"click\":\"http://tracker:8085/series/\\d+\"", json);
    }

    [Fact]
    public async Task Nothing_is_sent_while_the_phone_is_off()
    {
        _bed.Tmdb.AddShow(95396, "Severance", 2022, "Returning Series", null, (1, [Day(-30), Day(0)]));
        _bed.AddFile(LibraryKind.Tv, "Severance (2022) [tmdbid-95396]/Season 01/Severance - S01E01.mkv");
        await _bed.UpdateAsync();

        await RunAsync();

        Assert.Empty(_ntfy.Requests);
        using var db = _bed.NewDb();
        Assert.Equal(1, await db.Notifications.CountAsync()); // Made all the same: the desktop app reads it.
    }

    private async Task<IReadOnlyList<Notification>> PlanAsync()
    {
        using var db = _bed.NewDb();
        return await new NotificationPlanner(db, new LibraryQueries(db, _bed.Time), _bed.Time).PlanAsync(default);
    }

    private async Task RunAsync()
    {
        using var db = _bed.NewDb();
        var planner = new NotificationPlanner(db, new LibraryQueries(db, _bed.Time), _bed.Time);
        await new NotificationRunner(db, planner, new NtfySettingsStore(db), new NtfyClient(new HttpClient(_ntfy)), _bed.Time,
            NullLogger<NotificationRunner>.Instance).RunAsync(default);
    }

    public void Dispose()
    {
        _ntfy.Dispose();
        _bed.Dispose();
    }

    private sealed class FakeNtfy : HttpMessageHandler
    {
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

        public List<(string Address, string Json)> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add((request.RequestUri!.ToString(), await request.Content!.ReadAsStringAsync(cancellationToken)));
            return new HttpResponseMessage(Status);
        }
    }
}
