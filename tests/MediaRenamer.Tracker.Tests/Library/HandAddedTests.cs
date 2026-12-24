using MediaRenamer.Core.Library;
using MediaRenamer.Core.Metadata;
using MediaRenamer.Core.Tracking;
using MediaRenamer.Tracker.Library;
using Microsoft.Extensions.Logging.Abstractions;
using static MediaRenamer.Tracker.Tests.Library.LibraryTestBed;

namespace MediaRenamer.Tracker.Tests.Library;

/// <summary>Shows and movies added by hand: tracked without files, kept by scans, joined to their files when they arrive.</summary>
public sealed class HandAddedTests : IDisposable
{
    private const int Severance = 95396;
    private const int Inception = 27205;
    private readonly LibraryTestBed _bed = new();

    public HandAddedTests()
    {
        _bed.Tmdb.AddShow(Severance, "Severance", 2022, "Returning Series", Day(5), (1, [Day(-30), Day(-23)]), (2, [Day(-2), Day(5)]));
        _bed.Tmdb.Movies[Inception] = new MovieSummary(Inception, "Inception", 2010, null, null, null);
    }

    [Fact]
    public async Task A_show_added_by_hand_gets_its_episodes_and_is_never_missing()
    {
        var (id, added) = await EditAsync(e => e.AddShowAsync(Severance, LibraryKind.Tv, "Severance", 2022, null, default));
        await _bed.UpdateAsync();

        Assert.True(added);
        var detail = (await _bed.QueryAsync(q => q.SeriesDetailAsync(id, default)))!;
        Assert.True(detail.Series.AddedByHand);
        Assert.Null(detail.Series.FolderName);
        Assert.Equal(0, detail.Series.Missing);
        Assert.Equal(3, detail.Series.Aired);
        Assert.Equal(EpisodeState.Aired, detail.Seasons.Single(s => s.Number == 2).Episodes[0].State);
        Assert.Empty(await _bed.QueryAsync(q => q.MissingAsync(default)));
        var next = Assert.Single(await _bed.QueryAsync(q => q.UpcomingAsync(30, default)));
        Assert.Equal((2, 2), (next.Season, next.Number));
    }

    [Fact]
    public async Task Adding_the_same_show_again_opens_the_one_already_tracked()
    {
        var first = await EditAsync(e => e.AddShowAsync(Severance, LibraryKind.Tv, "Severance", 2022, null, default));

        var again = await EditAsync(e => e.AddShowAsync(Severance, LibraryKind.Tv, "Severance", 2022, null, default));

        Assert.Equal((first.Id, false), again);
    }

    [Fact]
    public async Task Ticks_on_a_show_added_by_hand_stay_in_the_tracker()
    {
        await _bed.ConnectJellyfinAsync();
        var (id, _) = await EditAsync(e => e.AddShowAsync(Severance, LibraryKind.Tv, "Severance", 2022, null, default));
        await _bed.UpdateAsync();
        var season1 = (await _bed.QueryAsync(q => q.SeriesDetailAsync(id, default)))!.Seasons.Single(s => s.Number == 1);

        var result = await EditAsync(e => e.SetEpisodesWatchedAsync([.. season1.Episodes.Select(x => x.Id)], true, default));

        Assert.Equal(new WatchedResult(2, 0), result); // Nothing waits for Jellyfin.
        Assert.Equal(2, (await _bed.QueryAsync(q => q.SeriesDetailAsync(id, default)))!.Series.Watched);
    }

    [Fact]
    public async Task When_the_files_arrive_the_show_is_joined_and_its_ticks_reach_jellyfin()
    {
        await _bed.ConnectJellyfinAsync();
        var (id, _) = await EditAsync(e => e.AddShowAsync(Severance, LibraryKind.Tv, "Severance", 2022, null, default));
        await _bed.UpdateAsync();
        var pilot = (await _bed.QueryAsync(q => q.SeriesDetailAsync(id, default)))!.Seasons.Single(s => s.Number == 1).Episodes[0];
        await EditAsync(e => e.SetEpisodesWatchedAsync([pilot.Id], true, default));

        _bed.AddFile(LibraryKind.Tv, "Severance (2022) [tmdbid-95396]/Season 01/Severance - S01E01.mkv");
        _bed.Jellyfin.AddSeries("s1", Severance, "/media/TvShows/Severance (2022) [tmdbid-95396]");
        _bed.Jellyfin.AddEpisode("e1", "s1", 1, 1);
        await _bed.UpdateAsync();

        var show = Assert.Single(await _bed.QueryAsync(q => q.SeriesAsync(default)));
        Assert.False(show.AddedByHand);
        Assert.Equal("Severance (2022) [tmdbid-95396]", show.FolderName);
        Assert.Equal(1, show.Watched);
        Assert.True(_bed.Jellyfin.Get("e1").Played);
    }

    [Fact]
    public async Task A_scan_keeps_what_was_added_by_hand()
    {
        await EditAsync(e => e.AddShowAsync(Severance, LibraryKind.Anime, "Severance", 2022, null, default));
        await EditAsync(e => e.AddMovieAsync(Inception, "Inception", 2010, null, default));
        _bed.AddFile(LibraryKind.Tv, "Other (2020)/Season 01/Other - S01E01.mkv");

        await _bed.UpdateAsync(expectError: true); // "Other" isn't on the fake TMDB.
        await _bed.UpdateAsync(expectError: true);

        var series = await _bed.QueryAsync(q => q.SeriesAsync(default));
        Assert.Equal("Anime", series.Single(s => s.AddedByHand).Library);
        Assert.True(Assert.Single(await _bed.QueryAsync(q => q.MoviesAsync(default))).AddedByHand);
    }

    [Fact]
    public async Task A_movie_added_by_hand_keeps_its_tick_when_its_file_arrives()
    {
        await _bed.ConnectJellyfinAsync();
        var (id, _) = await EditAsync(e => e.AddMovieAsync(Inception, "Inception", 2010, null, default));
        Assert.Equal(new WatchedResult(1, 0), await EditAsync(e => e.SetMovieWatchedAsync(id, true, default)));

        _bed.AddFile(LibraryKind.Movies, "Inception (2010) [tmdbid-27205]/Inception (2010).mkv");
        _bed.Jellyfin.AddMovie("m1", Inception, "/media/Movies/Inception (2010) [tmdbid-27205]/Inception (2010).mkv");
        await _bed.UpdateAsync();

        var movie = Assert.Single(await _bed.QueryAsync(q => q.MoviesAsync(default)));
        Assert.False(movie.AddedByHand);
        Assert.True(movie.Watched);
        Assert.True(_bed.Jellyfin.Get("m1").Played);
    }

    [Fact]
    public async Task Only_what_was_added_by_hand_can_be_removed()
    {
        var (handId, _) = await EditAsync(e => e.AddShowAsync(Severance, LibraryKind.Tv, "Severance", 2022, null, default));
        _bed.Tmdb.AddShow(1396, "Breaking Bad", 2008, "Ended", null, (1, [Day(-3000)]));
        _bed.AddFile(LibraryKind.Tv, "Breaking Bad (2008) [tmdbid-1396]/Season 01/Breaking Bad - S01E01.mkv");
        await _bed.UpdateAsync();
        var scannedId = (await _bed.QueryAsync(q => q.SeriesAsync(default))).Single(s => !s.AddedByHand).Id;

        Assert.False(await EditAsync(e => e.RemoveShowAsync(scannedId, default)));
        Assert.True(await EditAsync(e => e.RemoveShowAsync(handId, default)));

        Assert.Equal("Breaking Bad", Assert.Single(await _bed.QueryAsync(q => q.SeriesAsync(default))).Title);
    }

    private async Task<T> EditAsync<T>(Func<LibraryEdits, Task<T>> edit)
    {
        using var db = _bed.NewDb();
        var worker = new LibraryWorker(null!, new TrackerSchedule(Microsoft.Extensions.Options.Options.Create(_bed.Options)), NullLogger<LibraryWorker>.Instance);
        return await edit(new LibraryEdits(db, _bed.WatchSync(db), worker, _bed.Time));
    }

    private async Task EditAsync(Func<LibraryEdits, Task> edit) => await EditAsync(async e =>
    {
        await edit(e);
        return 0;
    });

    public void Dispose() => _bed.Dispose();
}
