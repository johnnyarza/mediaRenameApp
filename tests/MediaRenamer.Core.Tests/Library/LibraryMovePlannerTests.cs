using MediaRenamer.Core.Library;
using MediaRenamer.Core.Metadata;
using MediaRenamer.Core.Settings;

namespace MediaRenamer.Core.Tests.Library;

public class LibraryMovePlannerTests
{
    private static readonly string Tv = Path.Combine(Path.GetTempPath(), "lib", "TV Shows");
    private static readonly string Movies = Path.Combine(Path.GetTempPath(), "lib", "Movies");
    private static readonly string Downloads = Path.Combine(Path.GetTempPath(), "dl");
    private static readonly Dictionary<LibraryKind, string> Roots = new() { [LibraryKind.Tv] = Tv, [LibraryKind.Movies] = Movies };

    private static LibraryItem Episode(int episode, int season = 1, params string[] sidecars) => new(
        Path.Combine(Downloads, $"Breaking Bad - S{season:00}E{episode:00}.mkv"),
        [.. sidecars.Select(s => Path.Combine(Downloads, $"Breaking Bad - S{season:00}E{episode:00}{s}"))],
        LibraryKind.Tv,
        1396,
        "Breaking Bad",
        2008,
        "Breaking Bad (2008)",
        $"Season {season:00}",
        season);

    [Fact]
    public void New_show_and_season_folders_get_the_tmdb_tag_on_the_show_only()
    {
        var plan = LibraryMovePlanner.Plan([Episode(1, 1, ".en.srt")], Roots, new LibraryMoveOptions(), new FakeDisk());

        var job = Assert.Single(plan.Jobs);
        Assert.Equal(Path.Combine(Tv, "Breaking Bad (2008) [tmdbid-1396]", "Season 01", "Breaking Bad - S01E01.mkv"), job.File.TargetPath);
        Assert.Equal(Path.Combine(Tv, "Breaking Bad (2008) [tmdbid-1396]", "Season 01", "Breaking Bad - S01E01.en.srt"), Assert.Single(job.Sidecars).TargetPath);
        Assert.False(job.ReplaceExisting);
    }

    [Fact]
    public void Existing_show_and_season_folders_are_used_as_they_are()
    {
        var disk = new FakeDisk();
        disk.Folders[Tv] = ["Breaking Bad"];
        disk.Folders[Path.Combine(Tv, "Breaking Bad")] = ["Season 1"];

        var plan = LibraryMovePlanner.Plan([Episode(2)], Roots, new LibraryMoveOptions(), disk);

        Assert.Equal(Path.Combine(Tv, "Breaking Bad", "Season 1", "Breaking Bad - S01E02.mkv"), plan.Jobs[0].File.TargetPath);
    }

    [Fact]
    public void Sidecars_stay_behind_when_asked()
    {
        var plan = LibraryMovePlanner.Plan([Episode(1, 1, ".en.srt")], Roots, new LibraryMoveOptions(MoveSidecars: false), new FakeDisk());

        Assert.Empty(plan.Jobs[0].Sidecars);
    }

    [Fact]
    public void Movies_go_straight_into_their_folder()
    {
        var movie = new LibraryItem(Path.Combine(Downloads, "Dune (2021).mkv"), [], LibraryKind.Movies, 438631, "Dune", 2021, "Dune (2021)");

        var plan = LibraryMovePlanner.Plan([movie], Roots, new LibraryMoveOptions(), new FakeDisk());

        Assert.Equal(Path.Combine(Movies, "Dune (2021) [tmdbid-438631]", "Dune (2021).mkv"), plan.Jobs[0].File.TargetPath);
    }

    [Fact]
    public void A_kind_without_a_library_folder_is_left_out()
    {
        var anime = Episode(1) with { Kind = LibraryKind.Anime };

        Assert.Empty(LibraryMovePlanner.Plan([anime], Roots, new LibraryMoveOptions(), new FakeDisk()).Jobs);
    }

    [Theory]
    [InlineData(ExistingFileChoice.Skip)]
    [InlineData(ExistingFileChoice.Replace)]
    [InlineData(ExistingFileChoice.KeepBoth)]
    public void A_file_already_in_the_library_follows_the_choice(ExistingFileChoice choice)
    {
        var disk = new FakeDisk();
        var season = Path.Combine(Tv, "Breaking Bad (2008) [tmdbid-1396]", "Season 01");
        disk.Folders[Tv] = ["Breaking Bad (2008) [tmdbid-1396]"];
        disk.Folders[Path.Combine(Tv, "Breaking Bad (2008) [tmdbid-1396]")] = ["Season 01"];
        disk.Files.Add(Path.Combine(season, "Breaking Bad - S01E01.mkv"));
        disk.Files.Add(Path.Combine(season, "Breaking Bad - S01E01 (2).mkv"));

        var plan = LibraryMovePlanner.Plan([Episode(1, 1, ".en.srt"), Episode(2)], Roots, new LibraryMoveOptions(IfFileExists: choice), disk);

        Assert.Equal(new[] { "Breaking Bad - S01E01.mkv" }, plan.AlreadyThere);
        switch (choice)
        {
            case ExistingFileChoice.Skip:
                Assert.Single(plan.Jobs);
                Assert.Equal(Episode(1).VideoPath, Assert.Single(plan.Skipped));
                break;
            case ExistingFileChoice.Replace:
                Assert.True(plan.Jobs[0].ReplaceExisting);
                Assert.Equal(Path.Combine(season, "Breaking Bad - S01E01.mkv"), plan.Jobs[0].File.TargetPath);
                break;
            case ExistingFileChoice.KeepBoth:
                Assert.Equal(Path.Combine(season, "Breaking Bad - S01E01 (3).mkv"), plan.Jobs[0].File.TargetPath);
                Assert.Equal(Path.Combine(season, "Breaking Bad - S01E01 (3).en.srt"), plan.Jobs[0].Sidecars[0].TargetPath);
                break;
        }
    }

    [Fact]
    public void The_preview_draws_the_folder_tree_marks_new_folders_and_lists_sidecars_after_their_video()
    {
        var disk = new FakeDisk();
        disk.Folders[Tv] = ["Breaking Bad (2008)"];
        var items = Enumerable.Range(1, 6).Select(e => Episode(e, 2)).Append(Episode(1, 1, ".en.srt")).ToList();

        var plan = LibraryMovePlanner.Plan(items, Roots, new LibraryMoveOptions(), disk);

        var sep = Path.DirectorySeparatorChar;
        Assert.Equal(
            new[]
            {
                $"{Tv}{sep}",
                $"└─ Breaking Bad (2008){sep}",
                $"   ├─ Season 01{sep} (new)",
                "   │  ├─ Breaking Bad - S01E01.mkv",
                "   │  └─ Breaking Bad - S01E01.en.srt",
                $"   └─ Season 02{sep} (new)",
                "      ├─ Breaking Bad - S02E01.mkv",
                "      ├─ Breaking Bad - S02E02.mkv",
                "      ├─ Breaking Bad - S02E03.mkv",
                "      ├─ Breaking Bad - S02E04.mkv",
                "      └─ … 2 more",
            },
            plan.Preview.Select(l => l.Prefix + l.Name + (l.IsNewFolder ? " (new)" : string.Empty)));
    }

    [Fact]
    public void A_show_TMDB_does_not_have_gets_its_TheTVDB_tag_and_its_tagged_folder_is_reused()
    {
        var item = Episode(1) with { TmdbId = 0, Title = "Dexter: Resurrection", FolderName = "Dexter - Resurrection (2025)" };
        item = item with { OtherFolderId = FolderId.Tvdb(452595) };

        var fresh = LibraryMovePlanner.Plan([item], Roots, new LibraryMoveOptions(), new FakeDisk());
        Assert.Equal(Path.Combine(Tv, "Dexter - Resurrection (2025) [tvdbid-452595]", "Season 01", "Breaking Bad - S01E01.mkv"), fresh.Jobs[0].File.TargetPath);

        var disk = new FakeDisk();
        disk.Folders[Tv] = ["Dexter (2006) [tmdbid-1405]", "Dexter Resurrection [tvdbid-452595]"];
        var again = LibraryMovePlanner.Plan([item], Roots, new LibraryMoveOptions(), disk);
        Assert.Equal(Path.Combine(Tv, "Dexter Resurrection [tvdbid-452595]", "Season 01", "Breaking Bad - S01E01.mkv"), again.Jobs[0].File.TargetPath);
    }

    [Fact]
    public void Loose_episodes_in_an_untagged_library_folder_go_into_a_new_tagged_folder()
    {
        var disk = new FakeDisk();
        disk.Folders[Tv] = ["breaking bad"];
        var item = Episode(1) with { VideoPath = Path.Combine(Tv, "breaking bad", "Breaking Bad - S01E01.mkv") };

        var plan = LibraryMovePlanner.Plan([item], Roots, new LibraryMoveOptions(), disk);

        Assert.Equal(Path.Combine(Tv, "Breaking Bad (2008) [tmdbid-1396]", "Season 01", "Breaking Bad - S01E01.mkv"), plan.Jobs[0].File.TargetPath);
    }

    [Fact]
    public void Loose_episodes_in_a_show_folder_with_seasons_join_it()
    {
        var disk = new FakeDisk();
        disk.Folders[Tv] = ["breaking bad"];
        disk.Folders[Path.Combine(Tv, "breaking bad")] = ["Season 1"];
        var item = Episode(2, 2) with { VideoPath = Path.Combine(Tv, "breaking bad", "Breaking Bad - S02E02.mkv") };

        var plan = LibraryMovePlanner.Plan([item], Roots, new LibraryMoveOptions(), disk);

        Assert.Equal(Path.Combine(Tv, "breaking bad", "Season 02", "Breaking Bad - S02E02.mkv"), plan.Jobs[0].File.TargetPath);
    }

    [Fact]
    public void An_existing_untagged_show_folder_is_offered_its_tag()
    {
        var disk = new FakeDisk();
        disk.Folders[Tv] = ["Breaking Bad"];
        disk.Folders[Path.Combine(Tv, "Breaking Bad")] = ["Season 1"];

        var plan = LibraryMovePlanner.Plan([Episode(2), Episode(3)], Roots, new LibraryMoveOptions(), disk);

        var folder = Assert.Single(plan.UntaggedFolders);
        Assert.Equal((Path.Combine(Tv, "Breaking Bad"), Path.Combine(Tv, "Breaking Bad [tmdbid-1396]")), (folder.SourcePath, folder.TargetPath));
    }

    [Fact]
    public void Tagged_and_new_folders_are_not_offered_a_tag()
    {
        var disk = new FakeDisk();
        disk.Folders[Tv] = ["Breaking Bad (2008) [tmdbid-1396]"];

        Assert.Empty(LibraryMovePlanner.Plan([Episode(2)], Roots, new LibraryMoveOptions(), disk).UntaggedFolders);
        Assert.Empty(LibraryMovePlanner.Plan([Episode(2)], Roots, new LibraryMoveOptions(), new FakeDisk()).UntaggedFolders);
    }

    private static readonly string Anime = Path.Combine(Path.GetTempPath(), "lib", "Animes");
    private static readonly Dictionary<LibraryKind, string> VideoRoots = new() { [LibraryKind.Tv] = Tv, [LibraryKind.Anime] = Anime };

    [Fact]
    public void A_show_TMDB_calls_TV_joins_its_folder_in_the_anime_library()
    {
        // Chinese animation isn't anime to TMDB's data, but the user keeps it with the anime.
        var disk = new FakeDisk();
        disk.Folders[Anime] = ["Breaking Bad (2008) [tmdbid-1396]"];

        var plan = LibraryMovePlanner.Plan([Episode(3)], VideoRoots, new LibraryMoveOptions(), disk);

        Assert.Equal(Path.Combine(Anime, "Breaking Bad (2008) [tmdbid-1396]", "Season 01", "Breaking Bad - S01E03.mkv"), plan.Jobs[0].File.TargetPath);
    }

    [Fact]
    public void A_file_already_in_the_anime_library_stays_in_it()
    {
        var disk = new FakeDisk();
        disk.Folders[Anime] = ["breaking bad"];
        var item = Episode(1) with { VideoPath = Path.Combine(Anime, "breaking bad", "Breaking Bad - S01E01.mkv") };

        var plan = LibraryMovePlanner.Plan([item], VideoRoots, new LibraryMoveOptions(), disk);

        Assert.Equal(Path.Combine(Anime, "Breaking Bad (2008) [tmdbid-1396]", "Season 01", "Breaking Bad - S01E01.mkv"), plan.Jobs[0].File.TargetPath);
    }

    [Fact]
    public void The_show_folder_in_its_own_library_wins_over_the_other()
    {
        var disk = new FakeDisk();
        disk.Folders[Tv] = ["Breaking Bad"];
        disk.Folders[Anime] = ["Breaking Bad (2008) [tmdbid-1396]"];

        var plan = LibraryMovePlanner.Plan([Episode(2)], VideoRoots, new LibraryMoveOptions(), disk);

        Assert.StartsWith(Path.Combine(Tv, "Breaking Bad") + Path.DirectorySeparatorChar, plan.Jobs[0].File.TargetPath, StringComparison.Ordinal);
    }

    [Fact]
    public void A_new_show_from_downloads_goes_where_its_kind_says()
    {
        var plan = LibraryMovePlanner.Plan([Episode(1)], VideoRoots, new LibraryMoveOptions(), new FakeDisk());

        Assert.StartsWith(Tv + Path.DirectorySeparatorChar, plan.Jobs[0].File.TargetPath, StringComparison.Ordinal);
    }

    private static readonly string Music = Path.Combine(Path.GetTempPath(), "lib", "Music");

    private static LibraryItem Song(string name, params string[] art) => new(
        Path.Combine(Downloads, "OK Computer", name),
        [.. art.Select(a => Path.Combine(Downloads, "OK Computer", a))],
        LibraryKind.Music,
        0,
        "Radiohead",
        1997,
        "Radiohead",
        "OK Computer (1997)")
    {
        AlbumTitle = "OK Computer",
    };

    private static readonly Dictionary<LibraryKind, string> MusicRoots = new() { [LibraryKind.Music] = Music };

    [Fact]
    public void Music_goes_into_artist_and_album_folders_without_an_id_tag()
    {
        var plan = LibraryMovePlanner.Plan([Song("02 - Paranoid Android.flac", "cover.jpg")], MusicRoots, new LibraryMoveOptions(), new FakeDisk());

        var job = Assert.Single(plan.Jobs);
        Assert.Equal(Path.Combine(Music, "Radiohead", "OK Computer (1997)", "02 - Paranoid Android.flac"), job.File.TargetPath);
        Assert.Equal(Path.Combine(Music, "Radiohead", "OK Computer (1997)", "cover.jpg"), Assert.Single(job.Sidecars).TargetPath);
    }

    [Fact]
    public void Existing_artist_and_album_folders_are_used_even_named_a_little_differently()
    {
        var disk = new FakeDisk();
        disk.Folders[Music] = ["radiohead"];
        disk.Folders[Path.Combine(Music, "radiohead")] = ["OK Computer", "Kid A (2000)"];

        var plan = LibraryMovePlanner.Plan([Song("03 - Subterranean Homesick Alien.flac")], MusicRoots, new LibraryMoveOptions(), disk);

        Assert.Equal(Path.Combine(Music, "radiohead", "OK Computer", "03 - Subterranean Homesick Alien.flac"), plan.Jobs[0].File.TargetPath);
    }

    [Fact]
    public void An_album_of_another_year_is_another_folder()
    {
        var disk = new FakeDisk();
        disk.Folders[Music] = ["Radiohead"];
        disk.Folders[Path.Combine(Music, "Radiohead")] = ["OK Computer (2017)"];

        var plan = LibraryMovePlanner.Plan([Song("01 - Airbag.flac")], MusicRoots, new LibraryMoveOptions(), disk);

        Assert.Equal(Path.Combine(Music, "Radiohead", "OK Computer (1997)", "01 - Airbag.flac"), plan.Jobs[0].File.TargetPath);
    }

    [Fact]
    public void Album_art_goes_along_once_and_never_over_a_cover_already_there_even_without_moving_sidecars()
    {
        var disk = new FakeDisk();
        disk.Folders[Music] = ["Radiohead"];
        disk.Folders[Path.Combine(Music, "Radiohead")] = ["OK Computer (1997)"];
        disk.Files.Add(Path.Combine(Music, "Radiohead", "OK Computer (1997)", "folder.jpg"));
        var first = Song("01 - Airbag.flac", "cover.jpg", "folder.jpg");
        var second = Song("02 - Paranoid Android.flac", "cover.jpg");

        var plan = LibraryMovePlanner.Plan([first, second], MusicRoots, new LibraryMoveOptions(MoveSidecars: false), disk);

        Assert.Equal(["cover.jpg"], plan.Jobs[0].Sidecars.Select(s => Path.GetFileName(s.TargetPath)));
        Assert.Empty(plan.Jobs[1].Sidecars);
    }

    private sealed class FakeDisk : ILibraryDisk
    {
        public Dictionary<string, string[]> Folders { get; } = new(StringComparer.OrdinalIgnoreCase);

        public HashSet<string> Files { get; } = new(StringComparer.OrdinalIgnoreCase);

        public IReadOnlyList<string> FolderNames(string path) => Folders.TryGetValue(path, out var names) ? names : [];

        public bool FileExists(string path) => Files.Contains(path);
    }
}
