using MediaRenamer.Tracker.Library;
using Microsoft.Extensions.Options;

namespace MediaRenamer.Tracker.Tests.Library;

/// <summary>Scan and sync intervals: from the configuration, then as chosen on the settings page.</summary>
public sealed class TrackerScheduleTests : IDisposable
{
    private readonly LibraryTestBed _bed = new();

    [Fact]
    public async Task Starts_from_the_configuration()
    {
        var schedule = NewSchedule(scanHours: 6, syncMinutes: 15);
        using var db = _bed.NewDb();

        await schedule.LoadAsync(db);

        Assert.Equal(TimeSpan.FromHours(6), schedule.ScanEvery);
        Assert.Equal(TimeSpan.FromMinutes(15), schedule.SyncEvery);
    }

    [Fact]
    public async Task A_choice_on_the_settings_page_is_kept_and_wins_over_the_configuration()
    {
        var schedule = NewSchedule(scanHours: 6, syncMinutes: 15);
        var changed = 0;
        schedule.Changed += () => changed++;
        using (var db = _bed.NewDb())
        {
            await schedule.SetAsync(db, scanEvery: null, syncEvery: TimeSpan.FromHours(1));
        }

        Assert.Equal(1, changed);
        var restarted = NewSchedule(scanHours: 6, syncMinutes: 15);
        using (var db = _bed.NewDb())
        {
            await restarted.LoadAsync(db);
        }

        Assert.Null(restarted.ScanEvery);
        Assert.Equal(TimeSpan.FromHours(1), restarted.SyncEvery);
    }

    private TrackerSchedule NewSchedule(double scanHours, double syncMinutes) =>
        new(Options.Create(new TrackerOptions { ScanIntervalHours = scanHours, JellyfinSyncMinutes = syncMinutes }));

    public void Dispose() => _bed.Dispose();
}
