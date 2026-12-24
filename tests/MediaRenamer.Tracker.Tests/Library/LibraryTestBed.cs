using MediaRenamer.Core.Library;
using MediaRenamer.Tracker.Data;
using MediaRenamer.Tracker.Jellyfin;
using MediaRenamer.Tracker.Library;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace MediaRenamer.Tracker.Tests.Library;

/// <summary>Library folders in a temp folder, a real SQLite database, a fake TMDB and a fixed clock.</summary>
internal sealed class LibraryTestBed : IDisposable
{
    public static readonly DateOnly Today = new(2026, 12, 21);

    private readonly string _folder = Directory.CreateTempSubdirectory("tracker-library-").FullName;
    private readonly LibraryLock _lock = new();
    private readonly EphemeralDataProtectionProvider _protection = new();

    public LibraryTestBed()
    {
        Options = new TrackerOptions
        {
            DatabasePath = Path.Combine(_folder, "tracker.db"),
            TvFolder = Directory.CreateDirectory(Path.Combine(_folder, "TvShows")).FullName,
            AnimeFolder = Directory.CreateDirectory(Path.Combine(_folder, "Anime")).FullName,
            MovieFolder = Directory.CreateDirectory(Path.Combine(_folder, "Movies")).FullName,
            TmdbApiKey = "test",
        };
        using var db = NewDb();
        DatabaseSetup.PrepareAsync(db, Options).GetAwaiter().GetResult();
    }

    public TrackerOptions Options { get; }

    public FakeMetadataProvider Tmdb { get; } = new();

    public FixedTime Time { get; } = new(new DateTimeOffset(Today.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero));

    public static DateOnly Day(int offset) => Today.AddDays(offset);

    /// <summary>Creates an empty video file under a library folder, e.g. AddFile(LibraryKind.Tv, "Show (2008)/Season 01/Show - S01E01.mkv").</summary>
    public string AddFile(LibraryKind kind, string relativePath)
    {
        var path = Path.Combine(RootOf(kind), relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, [1]);
        return path;
    }

    public string RootOf(LibraryKind kind) => kind switch
    {
        LibraryKind.Tv => Options.TvFolder!,
        LibraryKind.Anime => Options.AnimeFolder!,
        _ => Options.MovieFolder!,
    };

    public FakeJellyfin Jellyfin { get; } = new();

    public JellyfinState JellyfinState { get; } = new();

    /// <param name="expectError">False (the default) checks that the update reported no problem.</param>
    public async Task UpdateAsync(bool refreshJellyfinFirst = false, bool expectError = false)
    {
        using var db = NewDb();
        var update = new LibraryUpdate(
            new LibraryScanner(db, NullLogger<LibraryScanner>.Instance),
            new TmdbMatcher(db, Tmdb),
            new SeriesRefresher(db, Tmdb, Time),
            new EpisodeLinker(db),
            new HandAddedJoiner(db),
            JellyfinConnection(db),
            JellyfinClient,
            WatchSync(db),
            _lock,
            Microsoft.Extensions.Options.Options.Create(Options),
            State,
            Time,
            NullLogger<LibraryUpdate>.Instance);
        await update.RunAsync(refreshJellyfinFirst, CancellationToken.None);
        if (!expectError)
        {
            Assert.Null(State.Status.LastError);
        }
    }

    public async Task ConnectJellyfinAsync()
    {
        using var db = NewDb();
        var (session, userName, isAdmin) = await JellyfinClient.SignInAsync(FakeJellyfin.Address, "viewer", "pw", default);
        await JellyfinConnection(db).SaveAsync(session, userName, isAdmin, default);
    }

    public JellyfinClient JellyfinClient => new(new HttpClient(Jellyfin, disposeHandler: false), TimeSpan.FromMilliseconds(1));

    public JellyfinConnection JellyfinConnection(TrackerDbContext db) => new(db, _protection);

    public WatchSync WatchSync(TrackerDbContext db) => new(db, JellyfinConnection(db), JellyfinClient, JellyfinState, Time);

    public ScanState State { get; } = new();

    public async Task<T> QueryAsync<T>(Func<LibraryQueries, Task<T>> query)
    {
        using var db = NewDb();
        return await query(new LibraryQueries(db, Time));
    }

    public TrackerDbContext NewDb() =>
        new(new DbContextOptionsBuilder<TrackerDbContext>().UseSqlite($"Data Source={Options.DatabasePath}").Options);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_folder, recursive: true);
    }
}
