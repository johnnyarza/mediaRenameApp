using MediaRenamer.Core.Watching;

namespace MediaRenamer.Core.Tests.Watching;

public sealed class DownloadWatchTests : IDisposable
{
    private const string Folder = @"\\nas\Torrents";

    private readonly string _ledgerPath = Path.Combine(Path.GetTempPath(), "mr-tests", Guid.NewGuid().ToString("N"), "watch.json");
    private readonly StepClock _clock = new(new DateTimeOffset(2026, 12, 23, 20, 0, 0, TimeSpan.Zero));
    private readonly List<WatchedFile> _files = [];
    private bool _offline;

    private WatchLedger Ledger { get; }

    private DownloadWatch Watch { get; }

    public DownloadWatchTests()
    {
        Ledger = new WatchLedger(_ledgerPath);
        Watch = new DownloadWatch(Ledger, _ => _offline ? throw new IOException("The network path was not found.") : [.. _files], _clock);
    }

    private WatchedFile Add(string name, long size, TimeSpan writtenAgo)
    {
        var file = new WatchedFile(Path.Combine(Folder, name), size, (_clock.Now - writtenAgo).UtcDateTime);
        _files.RemoveAll(f => f.Path == file.Path);
        _files.Add(file);
        return file;
    }

    [Fact]
    public void Files_already_in_a_folder_when_the_watch_starts_are_left_alone()
    {
        Add("Old.Show.S01E01.mkv", 100, TimeSpan.FromDays(3));

        AssertNothing(Watch.Look([Folder]));
        _clock.Advance(TimeSpan.FromMinutes(5));
        Assert.Empty(Watch.Look([Folder]).Finished);
    }

    [Fact]
    public void A_new_file_is_finished_once_it_stays_the_same_for_the_settle_time()
    {
        Watch.Look([Folder]);
        Add("Show.S01E02.mkv", 100, TimeSpan.Zero);

        var first = Watch.Look([Folder]);
        Assert.Empty(first.Finished);
        Assert.True(first.Settling);

        _clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Empty(Watch.Look([Folder]).Finished);

        _clock.Advance(TimeSpan.FromMinutes(1));
        var done = Watch.Look([Folder]);
        Assert.Equal("Show.S01E02.mkv", Path.GetFileName(Assert.Single(done.Finished).Path));
        Assert.False(done.Settling);
    }

    [Fact]
    public void Check_now_finds_a_file_that_stays_the_same_for_a_few_seconds()
    {
        Watch.Look([Folder]);
        Add("Show.S01E04.mkv", 100, TimeSpan.FromSeconds(30));

        Assert.True(Watch.Look([Folder], quick: true).Settling);
        _clock.Advance(DownloadWatch.QuickSettleTime);

        Assert.Equal("Show.S01E04.mkv", Path.GetFileName(Assert.Single(Watch.Look([Folder], quick: true).Finished).Path));
    }

    [Fact]
    public void Check_now_leaves_a_file_still_being_written()
    {
        Watch.Look([Folder]);
        Add("Show.S01E05.mkv", 100, TimeSpan.Zero);
        Watch.Look([Folder], quick: true);

        _clock.Advance(DownloadWatch.QuickSettleTime);
        Add("Show.S01E05.mkv", 200, TimeSpan.Zero);
        var round = Watch.Look([Folder], quick: true);

        Assert.Empty(round.Finished);
        Assert.True(round.Settling);
    }

    [Fact]
    public void A_file_that_keeps_changing_waits()
    {
        Watch.Look([Folder]);
        Add("Show.S01E03.mkv", 100, TimeSpan.Zero);
        Watch.Look([Folder]);

        _clock.Advance(TimeSpan.FromMinutes(1.5));
        Add("Show.S01E03.mkv", 100, TimeSpan.Zero); // Written again: the client is still filling it in.
        Watch.Look([Folder]);

        _clock.Advance(TimeSpan.FromMinutes(1.5));
        Assert.Empty(Watch.Look([Folder]).Finished);

        _clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Single(Watch.Look([Folder]).Finished);
    }

    [Fact]
    public void A_recorded_file_is_not_brought_up_again_even_renamed_in_place()
    {
        Watch.Look([Folder]);
        var file = Add("show.s01e04.mkv", 100, TimeSpan.Zero);
        Watch.Look([Folder]);
        _clock.Advance(DownloadWatch.SettleTime);
        var found = Watch.Look([Folder]).Finished;
        Ledger.Record(found, _clock.Now);

        _files.Clear();
        _files.Add(file with { Path = Path.Combine(Folder, "Show - S01E04 - Pilot.mkv") });
        AssertNothing(Watch.Look([Folder]));

        // Read back from watch.json, as at the next start.
        var again = new DownloadWatch(new WatchLedger(_ledgerPath), _ => [.. _files], _clock);
        AssertNothing(again.Look([Folder]));
    }

    [Fact]
    public void A_finished_file_not_recorded_comes_back_at_the_next_look()
    {
        Watch.Look([Folder]);
        Add("Show.S01E05.mkv", 100, TimeSpan.Zero);
        Watch.Look([Folder]);
        _clock.Advance(DownloadWatch.SettleTime);
        Assert.Single(Watch.Look([Folder]).Finished);

        Assert.Single(Watch.Look([Folder]).Finished); // The Rename screen was busy: it is offered again.
    }

    [Fact]
    public void A_folder_that_cannot_be_read_is_not_started_until_it_can()
    {
        Add("Old.mkv", 100, TimeSpan.FromDays(3));
        _offline = true;
        AssertNothing(Watch.Look([Folder]));
        Assert.False(Ledger.HasStarted(Folder));

        _offline = false;
        Watch.Look([Folder]);
        Assert.True(Ledger.HasStarted(Folder));
        _clock.Advance(TimeSpan.FromMinutes(5));
        Assert.Empty(Watch.Look([Folder]).Finished);
    }

    [Fact]
    public void A_handled_file_is_forgotten_a_while_after_it_left_the_folder()
    {
        Watch.Look([Folder]);
        var file = Add("Show.S01E06.mkv", 100, TimeSpan.Zero);
        Ledger.Record([file], _clock.Now);

        _files.Clear();
        _clock.Advance(WatchLedger.ForgetAfter + TimeSpan.FromDays(1));
        Watch.Look([Folder]);

        Assert.False(Ledger.IsHandled(file));
    }

    [Fact]
    public void An_album_waits_until_its_last_track_is_downloaded()
    {
        Watch.Look([Folder]);
        Music(@"Album\01.flac", 101, TimeSpan.Zero);
        Music(@"Album\02.flac.!qB", 50, TimeSpan.Zero, unfinished: true);
        Music(@"Album\CD2\01.flac", 103, TimeSpan.Zero);
        Add("Show.S01E07.mkv", 100, TimeSpan.Zero); // Sizes differ: a file is remembered by its size and time.
        Watch.Look([Folder]);
        _clock.Advance(DownloadWatch.SettleTime);

        var first = Watch.Look([Folder]);
        Assert.Equal("Show.S01E07.mkv", Path.GetFileName(Assert.Single(first.Finished).Path)); // The video doesn't wait.
        Assert.True(first.Settling);
        Ledger.Record(first.Finished, _clock.Now);

        _files.RemoveAll(f => f.IsUnfinished);
        Music(@"Album\02.flac", 102, TimeSpan.Zero);
        Watch.Look([Folder]);
        _clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Empty(Watch.Look([Folder]).Finished); // The new track hasn't settled yet, so the others wait for it.

        _clock.Advance(TimeSpan.FromMinutes(1));
        var album = Watch.Look([Folder]);
        Assert.Equal(3, album.Finished.Count);
        Assert.False(album.Settling);
    }

    [Fact]
    public void Albums_in_different_folders_do_not_wait_for_each_other()
    {
        Watch.Look([Folder]);
        Music(@"Done\01.mp3", 100, TimeSpan.Zero);
        Music(@"Coming\01.mp3.!qB", 50, TimeSpan.Zero, unfinished: true);
        Watch.Look([Folder]);
        _clock.Advance(DownloadWatch.SettleTime);

        Assert.Equal(@"Done\01.mp3", Path.GetRelativePath(Folder, Assert.Single(Watch.Look([Folder]).Finished).Path));
    }

    private void Music(string name, long size, TimeSpan writtenAgo, bool unfinished = false)
    {
        var file = new WatchedFile(Path.Combine(Folder, name), size, (_clock.Now - writtenAgo).UtcDateTime) { IsMusic = true, IsUnfinished = unfinished };
        _files.RemoveAll(f => f.Path == file.Path);
        _files.Add(file);
    }

    private static void AssertNothing(WatchRound round)
    {
        Assert.Empty(round.Finished);
        Assert.False(round.Settling);
    }

    public void Dispose()
    {
        var folder = Path.GetDirectoryName(_ledgerPath)!;
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
