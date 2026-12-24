using MediaRenamer.Core.Library;
using MediaRenamer.Core.Tracking;
using MediaRenamer.Tracker.Library;
using MediaRenamer.Tracker.Web;
using Microsoft.Extensions.Logging.Abstractions;
using static MediaRenamer.Tracker.Tests.Library.LibraryTestBed;

namespace MediaRenamer.Tracker.Tests.Library;

/// <summary>What the web pages change, and the sign-in they check.</summary>
public sealed class LibraryEditsTests : IDisposable
{
    private const string Folder = "Severance (2022) [tmdbid-95396]/";
    private readonly LibraryTestBed _bed = new();

    public LibraryEditsTests()
    {
        _bed.Tmdb.AddShow(95396, "Severance", 2022, "Returning Series", Day(5), (1, [Day(-30), Day(-23)]), (2, [Day(-2), Day(5)]));
        _bed.AddFile(LibraryKind.Tv, Folder + "Season 01/Severance - S01E01.mkv");
        _bed.AddFile(LibraryKind.Tv, Folder + "Season 01/Severance - S01E02.mkv");
        _bed.Jellyfin.AddSeries("s1", 95396);
        _bed.Jellyfin.AddEpisode("e1", "s1", 1, 1);
        _bed.Jellyfin.AddEpisode("e2", "s1", 1, 2);
    }

    [Fact]
    public async Task Marking_a_season_watched_writes_every_episode_to_jellyfin()
    {
        await _bed.ConnectJellyfinAsync();
        await _bed.UpdateAsync();
        var season1 = (await DetailAsync()).Seasons.Single(s => s.Number == 1);

        var changed = await EditAsync(e => e.SetEpisodesWatchedAsync([.. season1.Episodes.Select(x => x.Id)], true, default));

        Assert.Equal(new WatchedResult(2, 0), changed);
        Assert.True(_bed.Jellyfin.Get("e1").Played);
        Assert.True(_bed.Jellyfin.Get("e2").Played);
        var show = (await DetailAsync()).Series;
        Assert.Equal(2, show.Watched);
    }

    [Fact]
    public async Task Unaired_episodes_are_not_marked_watched()
    {
        await _bed.UpdateAsync();
        var season2 = (await DetailAsync()).Seasons.Single(s => s.Number == 2);

        var changed = await EditAsync(e => e.SetEpisodesWatchedAsync([.. season2.Episodes.Select(x => x.Id)], true, default));

        Assert.Equal(new WatchedResult(1, 1), changed); // Jellyfin isn't connected: waits for the next sync.
        Assert.Equal([true, false], (await DetailAsync()).Seasons.Single(s => s.Number == 2).Episodes.Select(x => x.Watched));
    }

    [Fact]
    public async Task An_unmonitored_season_is_not_missing()
    {
        await _bed.UpdateAsync();
        Assert.Equal(1, (await DetailAsync()).Series.Missing);

        await EditAsync(async e =>
        {
            await e.SetSeasonMonitoredAsync((await DetailAsync()).Series.Id, 2, false, default);
            return 0;
        });

        var detail = await DetailAsync();
        Assert.Equal(0, detail.Series.Missing);
        Assert.False(detail.Seasons.Single(s => s.Number == 2).Monitored);
    }

    [Fact]
    public async Task An_unmonitored_episode_leaves_the_missing_list_and_can_come_back()
    {
        await _bed.UpdateAsync();
        var missing = Assert.Single(await _bed.QueryAsync(q => q.MissingAsync(default)));
        Assert.Equal((2, 1), (missing.Season, missing.Number));

        await EditAsync(async e =>
        {
            await e.SetEpisodesMonitoredAsync([missing.Id], false, default);
            return 0;
        });

        Assert.Empty(await _bed.QueryAsync(q => q.MissingAsync(default)));
        var hidden = Assert.Single(await _bed.QueryAsync(q => q.MissingAsync(includeUnmonitored: true, default)));
        Assert.Equal(EpisodeState.NotMonitored, hidden.State);

        await EditAsync(async e =>
        {
            await e.SetSeasonMonitoredAsync((await DetailAsync()).Series.Id, 2, false, default);
            await e.SetEpisodesMonitoredAsync([missing.Id], true, default); // Turns its season back on too.
            return 0;
        });

        Assert.Single(await _bed.QueryAsync(q => q.MissingAsync(default)));
    }

    [Fact]
    public async Task Upcoming_episodes_carry_the_show_poster_and_library()
    {
        _bed.Tmdb.Posters[95396] = new Uri("https://image.tmdb.org/t/p/w342/sev.jpg");
        await _bed.UpdateAsync();

        var next = Assert.Single(await _bed.QueryAsync(q => q.UpcomingAsync(30, default)));

        Assert.Equal((2, 2), (next.Season, next.Number));
        Assert.Equal("Tv", next.Library);
        Assert.Equal("https://image.tmdb.org/t/p/w342/sev.jpg", next.PosterUrl);
    }

    [Fact]
    public async Task The_episode_shows_its_file_name()
    {
        await _bed.UpdateAsync();

        var episodes = (await DetailAsync()).Seasons.Single(s => s.Number == 1).Episodes;

        Assert.Equal("Severance - S01E01.mkv", episodes[0].FileName);
    }

    [Fact]
    public async Task Only_the_connected_jellyfin_user_can_sign_in_to_the_web_pages()
    {
        Assert.Equal(WebSignIn.NotConnected, (await SignInAsync("viewer", "pw")).Problem);

        await _bed.ConnectJellyfinAsync();

        var (user, _) = await SignInAsync("viewer", "pw");
        Assert.Equal("viewer", user!.Identity!.Name);
        Assert.Equal(1, _bed.Jellyfin.WebLogouts);
        Assert.Equal("Jellyfin didn't accept this user name and password.", (await SignInAsync("viewer", "wrong")).Problem);
        Assert.Equal("Sign in as viewer, the Jellyfin user the tracker is connected to.", (await SignInAsync("guest", "guest-pw")).Problem);

        using var db = _bed.NewDb();
        Assert.True(await new WebSignIn(_bed.JellyfinConnection(db), _bed.JellyfinClient).IsStillValidAsync(user, default));
        await _bed.JellyfinConnection(db).ClearAsync(default);
        Assert.False(await new WebSignIn(_bed.JellyfinConnection(db), _bed.JellyfinClient).IsStillValidAsync(user, default));
    }

    private async Task<(System.Security.Claims.ClaimsPrincipal? User, string? Problem)> SignInAsync(string userName, string password)
    {
        using var db = _bed.NewDb();
        return await new WebSignIn(_bed.JellyfinConnection(db), _bed.JellyfinClient).SignInAsync(userName, password, default);
    }

    private async Task<SeriesDetail> DetailAsync()
    {
        var id = (await _bed.QueryAsync(q => q.SeriesAsync(default))).Single().Id;
        return (await _bed.QueryAsync(q => q.SeriesDetailAsync(id, default)))!;
    }

    private async Task<T> EditAsync<T>(Func<LibraryEdits, Task<T>> edit)
    {
        using var db = _bed.NewDb();
        var worker = new LibraryWorker(null!, new TrackerSchedule(Microsoft.Extensions.Options.Options.Create(_bed.Options)), NullLogger<LibraryWorker>.Instance);
        return await edit(new LibraryEdits(db, _bed.WatchSync(db), worker, _bed.Time));
    }

    public void Dispose() => _bed.Dispose();
}
