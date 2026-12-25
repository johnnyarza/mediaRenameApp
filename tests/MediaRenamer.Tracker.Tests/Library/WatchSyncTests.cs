using MediaRenamer.Core.Library;
using MediaRenamer.Core.Tracking;
using static MediaRenamer.Tracker.Tests.Library.LibraryTestBed;

namespace MediaRenamer.Tracker.Tests.Library;

public sealed class WatchSyncTests : IDisposable
{
    private const string Folder = "Breaking Bad (2008) [tmdbid-1396]/Season 01/";
    private readonly LibraryTestBed _bed = new();

    public WatchSyncTests()
    {
        _bed.Tmdb.AddShow(1396, "Breaking Bad", 2008, "Ended", null, (1, [Day(-30), Day(-23)]));
        _bed.AddFile(LibraryKind.Tv, Folder + "Breaking Bad - S01E01.mkv");
        _bed.AddFile(LibraryKind.Tv, Folder + "Breaking Bad - S01E02.mkv");
        _bed.Jellyfin.AddSeries("s1", 1396);
        _bed.Jellyfin.AddEpisode("e1", "s1", 1, 1).Played = true;
        _bed.Jellyfin.AddEpisode("e2", "s1", 1, 2);
    }

    [Fact]
    public async Task Reads_the_watched_state_from_jellyfin()
    {
        await _bed.ConnectJellyfinAsync();

        await _bed.UpdateAsync();

        Assert.Equal([true, false], (await EpisodesAsync()).Select(e => e.Watched));
    }

    [Fact]
    public async Task Each_sync_reads_jellyfin_s_version_again()
    {
        await _bed.ConnectJellyfinAsync();
        await _bed.UpdateAsync();
        Assert.Equal("12.4.0", _bed.JellyfinState.Version);

        _bed.Jellyfin.Version = "12.5.0"; // Jellyfin updated while the tracker runs.
        await _bed.UpdateAsync();

        Assert.Equal("12.5.0", _bed.JellyfinState.Version);
    }

    [Fact]
    public async Task Ticking_in_the_app_writes_to_jellyfin()
    {
        await _bed.ConnectJellyfinAsync();
        await _bed.UpdateAsync();

        await SetWatchedAsync(episodeNumber: 2, watched: true);

        Assert.True(_bed.Jellyfin.Get("e2").Played);
        Assert.True((await EpisodesAsync())[1].Watched);
    }

    [Fact]
    public async Task A_tick_made_before_the_episode_was_matched_is_written_when_it_is()
    {
        // Jellyfin hasn't picked up episode 2 yet when it is ticked.
        _bed.Jellyfin.Items.Remove(_bed.Jellyfin.Get("e2"));
        await _bed.ConnectJellyfinAsync();
        await _bed.UpdateAsync();
        Assert.False((await EpisodesAsync())[1].InJellyfin);
        await SetWatchedAsync(episodeNumber: 2, watched: true);

        _bed.Jellyfin.AddEpisode("e2", "s1", 1, 2);
        await _bed.UpdateAsync();

        Assert.True(_bed.Jellyfin.Get("e2").Played);
        Assert.True((await EpisodesAsync())[1] is { Watched: true, InJellyfin: true });
    }

    [Fact]
    public async Task A_tick_on_an_item_jellyfin_re_created_goes_to_the_new_item()
    {
        await _bed.ConnectJellyfinAsync();
        await _bed.UpdateAsync();

        // Jellyfin re-created episode 2 (new id) after a rename; the tracker still has the old id when it is ticked.
        _bed.Jellyfin.Items.Remove(_bed.Jellyfin.Get("e2"));
        _bed.Jellyfin.AddEpisode("e2-new", "s1", 1, 2);
        await SetWatchedAsync(episodeNumber: 2, watched: true);
        await _bed.UpdateAsync();

        Assert.True(_bed.Jellyfin.Get("e2-new").Played);
        Assert.True((await EpisodesAsync())[1].Watched);
    }

    [Fact]
    public async Task A_show_without_a_tmdb_id_in_jellyfin_is_found_by_its_folder()
    {
        _bed.Jellyfin.Items.Remove(_bed.Jellyfin.Get("s1"));
        _bed.Jellyfin.AddSeries("s1", tmdb: null, path: "/media/TvShows/Breaking Bad (2008) [tmdbid-1396]");
        await _bed.ConnectJellyfinAsync();

        await _bed.UpdateAsync();

        Assert.All(await EpisodesAsync(), e => Assert.True(e.InJellyfin));
        Assert.Equal([true, false], (await EpisodesAsync()).Select(e => e.Watched));
    }

    [Fact]
    public async Task Episodes_are_found_when_jellyfin_has_the_show_twice()
    {
        // After a rename Jellyfin can keep an old entry: episode 1 hangs under it, episode 2 under the new one.
        _bed.Jellyfin.Items.Clear();
        _bed.Jellyfin.AddSeries("s-new", tmdb: null, path: "/media/TvShows/Breaking Bad (2008) [tmdbid-1396]");
        _bed.Jellyfin.AddSeries("s-old", tmdb: 1396, path: "/media/TvShows/Breaking Bad (2008)");
        _bed.Jellyfin.AddEpisode("e1", "s-old", 1, 1).Played = true;
        _bed.Jellyfin.AddEpisode("e2", "s-new", 1, 2);
        await _bed.ConnectJellyfinAsync();

        await _bed.UpdateAsync();

        Assert.All(await EpisodesAsync(), e => Assert.True(e.InJellyfin));
        Assert.True((await EpisodesAsync())[0].Watched);
    }

    [Theory]
    [InlineData("/media/TvShows/Peacemaker (2022)", "Peacemaker (2022)")]
    [InlineData("/media/Movies/Dune (2021)/Dune (2021).mkv", "Dune (2021)")]
    [InlineData(@"D:\Media\TvShows\Dark (2017)\", "Dark (2017)")]
    [InlineData(null, null)]
    public void The_folder_name_is_read_from_jellyfins_path(string? path, string? folder) =>
        Assert.Equal(folder, MediaRenamer.Tracker.Jellyfin.JellyfinClient.FolderOf(path));

    [Fact]
    public async Task A_tick_made_while_jellyfin_is_down_is_written_later()
    {
        await _bed.ConnectJellyfinAsync();
        await _bed.UpdateAsync();

        _bed.Jellyfin.IsDown = true;
        await SetWatchedAsync(episodeNumber: 1, watched: false);
        await _bed.UpdateAsync(expectError: true);
        Assert.True(_bed.Jellyfin.Get("e1").Played);
        Assert.Contains("Couldn't reach Jellyfin", _bed.JellyfinState.LastError);

        _bed.Jellyfin.IsDown = false;
        await _bed.UpdateAsync();

        Assert.False(_bed.Jellyfin.Get("e1").Played);
        Assert.False((await EpisodesAsync())[0].Watched);
    }

    [Fact]
    public async Task An_item_jellyfin_recreated_after_a_rename_gets_its_state_back()
    {
        await _bed.ConnectJellyfinAsync();
        await _bed.UpdateAsync();

        // Jellyfin dropped the old item and made a new, unwatched one for the renamed file.
        _bed.Jellyfin.Items.Remove(_bed.Jellyfin.Get("e1"));
        _bed.Jellyfin.AddEpisode("e1-new", "s1", 1, 1);
        await _bed.UpdateAsync(refreshJellyfinFirst: true);

        Assert.Equal(1, _bed.Jellyfin.LibraryRefreshes);
        Assert.True(_bed.Jellyfin.Get("e1-new").Played);
        Assert.True((await EpisodesAsync())[0].Watched);
    }

    [Fact]
    public async Task Nothing_is_synced_without_a_jellyfin_sign_in()
    {
        await _bed.UpdateAsync(refreshJellyfinFirst: true);

        Assert.Equal(0, _bed.Jellyfin.LibraryRefreshes);
        Assert.All(await EpisodesAsync(), e => Assert.False(e.Watched));
    }

    private async Task<IReadOnlyList<EpisodeItem>> EpisodesAsync()
    {
        var id = Assert.Single(await _bed.QueryAsync(q => q.SeriesAsync(default))).Id;
        var detail = await _bed.QueryAsync(q => q.SeriesDetailAsync(id, default));
        return detail!.Seasons.Single(s => s.Number == 1).Episodes;
    }

    private async Task SetWatchedAsync(int episodeNumber, bool watched)
    {
        using var db = _bed.NewDb();
        var episode = db.Episodes.Single(e => e.Number == episodeNumber && e.Season.Number == 1);
        await _bed.WatchSync(db).SetWatchedAsync(episode, watched, default);
    }

    public void Dispose() => _bed.Dispose();
}
