using MediaRenamer.Core.Library;
using MediaRenamer.Core.Metadata;
using MediaRenamer.Core.Tracking;
using static MediaRenamer.Tracker.Tests.Library.LibraryTestBed;

namespace MediaRenamer.Tracker.Tests.Library;

public sealed class LibraryUpdateTests : IDisposable
{
    private const string BreakingBad = "Breaking Bad (2008) [tmdbid-1396]";
    private readonly LibraryTestBed _bed = new();

    public LibraryUpdateTests()
    {
        // Specials: one aired. Season 1: four aired. Season 2: one next week, one without a date.
        _bed.Tmdb.AddShow(1396, "Breaking Bad", 2008, "Returning Series", Day(7),
            (0, [Day(-100)]),
            (1, [Day(-30), Day(-23), Day(-16), Day(-9)]),
            (2, [Day(7), null]));
    }

    [Fact]
    public async Task Works_out_in_library_missing_and_upcoming()
    {
        _bed.AddFile(LibraryKind.Tv, $"{BreakingBad}/Season 01/Breaking Bad - S01E01 - Pilot.mkv");
        _bed.AddFile(LibraryKind.Tv, $"{BreakingBad}/Season 01/Breaking Bad - S01E02-E03.mkv");

        await _bed.UpdateAsync();

        var show = Assert.Single(await _bed.QueryAsync(q => q.SeriesAsync(default)));
        Assert.Equal((1396, 3, 1, 2), (show.TmdbId, show.InLibrary, show.Missing, show.Upcoming));
        var missing = Assert.Single(await _bed.QueryAsync(q => q.MissingAsync(default)));
        Assert.Equal((1, 4), (missing.Season, missing.Number));
        var upcoming = Assert.Single(await _bed.QueryAsync(q => q.UpcomingAsync(30, default)));
        Assert.Equal((2, 1, Day(7)), (upcoming.Season, upcoming.Number, upcoming.AirDate));
    }

    [Fact]
    public async Task Specials_are_not_monitored()
    {
        _bed.AddFile(LibraryKind.Tv, $"{BreakingBad}/Season 01/Breaking Bad - S01E01.mkv");

        await _bed.UpdateAsync();

        var detail = await _bed.QueryAsync(q => q.SeriesDetailAsync(1, default));
        var specials = detail!.Seasons.Single(s => s.Number == 0);
        Assert.False(specials.Monitored);
        Assert.Equal(EpisodeState.NotMonitored, Assert.Single(specials.Episodes).State);
        Assert.Equal(0, detail.Seasons[^1].Number);
    }

    [Fact]
    public async Task A_deleted_file_makes_its_episode_missing_again()
    {
        var file = _bed.AddFile(LibraryKind.Tv, $"{BreakingBad}/Season 01/Breaking Bad - S01E04.mkv");
        _bed.AddFile(LibraryKind.Tv, $"{BreakingBad}/Season 01/Breaking Bad - S01E01.mkv");
        await _bed.UpdateAsync();

        File.Delete(file);
        await _bed.UpdateAsync();

        var missing = await _bed.QueryAsync(q => q.MissingAsync(default));
        Assert.Equal([2, 3, 4], missing.Select(e => e.Number));
    }

    [Fact]
    public async Task An_empty_library_folder_forgets_nothing()
    {
        var file = _bed.AddFile(LibraryKind.Tv, $"{BreakingBad}/Season 01/Breaking Bad - S01E01.mkv");
        await _bed.UpdateAsync();

        File.Delete(file);
        Directory.Delete(Path.GetDirectoryName(Path.GetDirectoryName(file))!, recursive: true);
        await _bed.UpdateAsync();

        Assert.Equal(1, Assert.Single(await _bed.QueryAsync(q => q.SeriesAsync(default))).InLibrary);
    }

    [Fact]
    public async Task Episodes_tmdb_does_not_have_need_attention()
    {
        _bed.AddFile(LibraryKind.Tv, $"{BreakingBad}/Season 01/Breaking Bad - S01E09.mkv");
        _bed.AddFile(LibraryKind.Tv, "loose file S01E01.mkv");

        await _bed.UpdateAsync();

        var attention = await _bed.QueryAsync(q => q.AttentionAsync(default));
        Assert.Collection(attention,
            a => Assert.Contains("S01E09 isn't on TMDB", a.Problem),
            a => Assert.Equal(("loose file S01E01.mkv", "Tv"), (a.Path, a.Library)));
    }

    [Fact]
    public async Task Anime_absolute_numbers_count_across_seasons()
    {
        _bed.Tmdb.AddShow(209867, "Frieren", 2023, "Returning Series", null,
            (1, [.. Enumerable.Repeat<DateOnly?>(Day(-400), 28)]),
            (2, [.. Enumerable.Repeat<DateOnly?>(Day(-10), 10)]));
        _bed.AddFile(LibraryKind.Anime, "Frieren (2023) [tmdbid-209867]/[SubsPlease] Frieren - 30 (1080p).mkv");

        await _bed.UpdateAsync();

        var id = Assert.Single(await _bed.QueryAsync(q => q.SeriesAsync(default))).Id;
        var detail = await _bed.QueryAsync(q => q.SeriesDetailAsync(id, default));
        var inLibrary = detail!.Seasons.SelectMany(s => s.Episodes).Single(e => e.State == EpisodeState.InLibrary);
        Assert.Equal((2, 2), (inLibrary.Season, inLibrary.Number));
        Assert.Equal("Anime", detail.Series.Library);
    }

    [Fact]
    public async Task Untagged_folders_are_matched_by_title_and_year_or_need_attention()
    {
        _bed.Tmdb.ShowSearches["Breaking Bad"] = [new ShowSummary(1396, "Breaking Bad", 2008, null, null, null)];
        _bed.AddFile(LibraryKind.Tv, "Breaking Bad (2008)/Season 01/Breaking Bad - S01E01.mkv");
        _bed.AddFile(LibraryKind.Tv, "Unknown Show (2020)/Season 01/Unknown Show - S01E01.mkv");

        await _bed.UpdateAsync();

        var series = await _bed.QueryAsync(q => q.SeriesAsync(default));
        Assert.Equal(1396, series.Single(s => s.Title == "Breaking Bad").TmdbId);
        var unknown = series.Single(s => s.Title == "Unknown Show");
        Assert.Null(unknown.TmdbId);
        Assert.Contains("Not found on TMDB", unknown.Problem);
    }

    [Fact]
    public async Task A_folder_for_a_show_TMDB_does_not_have_is_looked_up_by_its_id_at_each_scan()
    {
        const string Folder = "Dexter - Resurrection (2025) [tvdbid-452595]";
        _bed.AddFile(LibraryKind.Tv, $"{Folder}/Season 01/Dexter - Resurrection - S01E01.mkv");

        await _bed.UpdateAsync();
        var attention = await _bed.QueryAsync(q => q.AttentionAsync(default));
        Assert.Contains("Not on TMDB yet", Assert.Single(attention).Problem);

        _bed.Tmdb.ShowsById["tvdb:452595"] = new ShowSummary(259909, "Dexter: Resurrection", 2025, null, null, null);
        _bed.Tmdb.AddShow(259909, "Dexter: Resurrection", 2025, "Returning Series", null, (1, [LibraryTestBed.Day(-30)]));
        await _bed.UpdateAsync();

        var series = Assert.Single(await _bed.QueryAsync(q => q.SeriesAsync(default)));
        Assert.Equal(259909, series.TmdbId);
        Assert.Empty(await _bed.QueryAsync(q => q.AttentionAsync(default)));
    }

    [Fact]
    public async Task Shows_are_not_fetched_again_until_due()
    {
        _bed.AddFile(LibraryKind.Tv, $"{BreakingBad}/Season 01/Breaking Bad - S01E01.mkv");
        await _bed.UpdateAsync();

        _bed.Time.Now = _bed.Time.Now.AddHours(6);
        await _bed.UpdateAsync();
        Assert.Equal(1, _bed.Tmdb.ShowRequests);

        _bed.Time.Now = _bed.Time.Now.AddDays(1);
        await _bed.UpdateAsync();
        Assert.Equal(2, _bed.Tmdb.ShowRequests);
    }

    [Fact]
    public async Task Movies_are_listed_with_their_tmdb_id()
    {
        _bed.Tmdb.MovieSearches["Heat"] = [new MovieSummary(949, "Heat", 1995, null, null, null)];
        _bed.Tmdb.Movies[27205] = new MovieSummary(27205, "Inception", 2010, null, null, new Uri("https://image.tmdb.org/t/p/w185/inception.jpg"));
        _bed.AddFile(LibraryKind.Movies, "Inception (2010) [tmdbid-27205]/Inception (2010).mkv");
        _bed.AddFile(LibraryKind.Movies, "Heat (1995)/Heat (1995) - part1.mkv");
        _bed.AddFile(LibraryKind.Movies, "Heat (1995)/Heat (1995) - part2.mkv");

        await _bed.UpdateAsync();

        var movies = await _bed.QueryAsync(q => q.MoviesAsync(default));
        Assert.Equal([("Heat", 949, 2), ("Inception", 27205, 1)], movies.Select(m => (m.Title, m.TmdbId ?? 0, m.Files)));
        Assert.Equal("https://image.tmdb.org/t/p/w185/inception.jpg", movies[1].PosterUrl);
    }

    [Fact]
    public async Task Extras_and_hidden_folders_are_skipped()
    {
        _bed.AddFile(LibraryKind.Tv, $"{BreakingBad}/Season 01/Breaking Bad - S01E01.mkv");
        _bed.AddFile(LibraryKind.Tv, $"{BreakingBad}/extras/Making of.mkv");
        _bed.AddFile(LibraryKind.Tv, $"{BreakingBad}/Season 01/.mediarenamer-replaced/x/Breaking Bad - S01E02.mkv");
        _bed.AddFile(LibraryKind.Tv, $"{BreakingBad}/Season 01/NC/NCOP.mkv");
        _bed.AddFile(LibraryKind.Tv, $"{BreakingBad}/Season 01/NCED2.mkv");
        _bed.AddFile(LibraryKind.Tv, $"{BreakingBad}/Season 01/[Group] OP 1.mkv");

        await _bed.UpdateAsync();

        Assert.Equal(1, _bed.State.Status.Files);
        Assert.Empty(await _bed.QueryAsync(q => q.AttentionAsync(default)));
    }

    [Fact]
    public async Task Names_that_could_not_be_read_are_read_again_at_the_next_scan()
    {
        _bed.AddFile(LibraryKind.Tv, $"{BreakingBad}/Season 01/Breaking Bad - S01E01.mkv");
        var unreadable = _bed.AddFile(LibraryKind.Tv, $"{BreakingBad}/Season 01/Breaking Bad.mkv");
        await _bed.UpdateAsync();
        Assert.Single(await _bed.QueryAsync(q => q.AttentionAsync(default)));

        // A file with the same size and date whose name can be read now (as after a parser update).
        using (var db = _bed.NewDb())
        {
            var row = db.MediaFiles.Single(f => f.Problem != null);
            row.RelativePath = $"{BreakingBad}/Season 01/Breaking Bad - S01E02.mkv";
            await db.SaveChangesAsync();
        }

        File.Move(unreadable, Path.Combine(Path.GetDirectoryName(unreadable)!, "Breaking Bad - S01E02.mkv"));
        await _bed.UpdateAsync();

        Assert.Empty(await _bed.QueryAsync(q => q.AttentionAsync(default)));
    }

    public void Dispose() => _bed.Dispose();
}
