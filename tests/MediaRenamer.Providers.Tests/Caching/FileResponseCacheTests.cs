using MediaRenamer.Providers.Caching;
using MediaRenamer.Providers.Tests.TestHelpers;

namespace MediaRenamer.Providers.Tests.Caching;

public class FileResponseCacheTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Returns_what_was_saved()
    {
        using var folder = new TempDirectory();
        var cache = new FileResponseCache(folder.Path, TimeSpan.FromDays(7), new ManualTimeProvider(Start));

        await cache.SetAsync("tv/95396?language=en-US", """{"id":95396}""");

        Assert.Equal("""{"id":95396}""", await cache.GetAsync("tv/95396?language=en-US"));
    }

    [Fact]
    public async Task Returns_null_for_a_request_never_saved()
    {
        using var folder = new TempDirectory();
        var cache = new FileResponseCache(folder.Path, TimeSpan.FromDays(7), new ManualTimeProvider(Start));

        Assert.Null(await cache.GetAsync("tv/1"));
    }

    [Fact]
    public async Task Forgets_responses_older_than_the_maximum_age()
    {
        using var folder = new TempDirectory();
        var clock = new ManualTimeProvider(Start);
        var cache = new FileResponseCache(folder.Path, TimeSpan.FromDays(7), clock);
        await cache.SetAsync("tv/1", "{}");

        clock.Now = Start.AddDays(6);
        Assert.NotNull(await cache.GetAsync("tv/1"));

        clock.Now = Start.AddDays(8);
        Assert.Null(await cache.GetAsync("tv/1"));
    }

    [Fact]
    public async Task Keeps_each_request_separate()
    {
        using var folder = new TempDirectory();
        var cache = new FileResponseCache(folder.Path, TimeSpan.FromDays(7), new ManualTimeProvider(Start));

        await cache.SetAsync("tv/1", "one");
        await cache.SetAsync("tv/2", "two");

        Assert.Equal("one", await cache.GetAsync("tv/1"));
        Assert.Equal("two", await cache.GetAsync("tv/2"));
    }

    [Fact]
    public async Task Treats_a_damaged_file_as_empty()
    {
        using var folder = new TempDirectory();
        var cache = new FileResponseCache(folder.Path, TimeSpan.FromDays(7), new ManualTimeProvider(Start));
        await cache.SetAsync("tv/1", "{}");

        foreach (var file in Directory.GetFiles(folder.Path))
        {
            await File.WriteAllTextAsync(file, "not a timestamp");
        }

        Assert.Null(await cache.GetAsync("tv/1"));
    }

    [Fact]
    public async Task Creates_the_folder_when_it_does_not_exist()
    {
        using var folder = new TempDirectory();
        var cacheFolder = Path.Combine(folder.Path, "cache");
        var cache = new FileResponseCache(cacheFolder, TimeSpan.FromDays(7), new ManualTimeProvider(Start));

        await cache.SetAsync("tv/1", "{}");

        Assert.Single(Directory.GetFiles(cacheFolder));
    }

    [Fact]
    public async Task Reports_its_size_and_can_be_cleared()
    {
        using var folder = new TempDirectory();
        var cache = new FileResponseCache(folder.Path, TimeSpan.FromDays(7), new ManualTimeProvider(Start));
        Assert.Equal(0, cache.GetSize());

        await cache.SetAsync("tv/1", new string('x', 1000));
        Assert.True(cache.GetSize() > 1000);

        cache.Clear();
        Assert.Equal(0, cache.GetSize());
        Assert.Null(await cache.GetAsync("tv/1"));
    }

    [Fact]
    public void Clearing_a_cache_that_was_never_written_does_nothing()
    {
        using var folder = new TempDirectory();
        var cache = new FileResponseCache(Path.Combine(folder.Path, "missing"), TimeSpan.FromDays(7), TimeProvider.System);

        cache.Clear();

        Assert.Equal(0, cache.GetSize());
    }
}
