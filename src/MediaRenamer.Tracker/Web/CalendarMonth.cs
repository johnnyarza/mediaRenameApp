using System.Globalization;

namespace MediaRenamer.Tracker.Web;

/// <summary>The month grid of the Upcoming page's Calendar view: whole weeks, Monday first.</summary>
public sealed record CalendarMonth(int Year, int Month)
{
    public DateOnly First => new(Year, Month, 1);

    public DateOnly Last => First.AddMonths(1).AddDays(-1);

    /// <summary>The first and last day shown: the Monday before the 1st to the Sunday after the last day.</summary>
    public (DateOnly From, DateOnly To) Shown => (First.AddDays(-DaysSinceMonday(First)), Last.AddDays(6 - DaysSinceMonday(Last)));

    public IEnumerable<DateOnly[]> Weeks()
    {
        var (from, to) = Shown;
        for (var monday = from; monday <= to; monday = monday.AddDays(7))
        {
            yield return [.. Enumerable.Range(0, 7).Select(monday.AddDays)];
        }
    }

    public CalendarMonth Previous => Of(First.AddMonths(-1));

    public CalendarMonth Next => Of(First.AddMonths(1));

    /// <summary>"December 2026".</summary>
    public string Title => First.ToString("MMMM yyyy", CultureInfo.InvariantCulture);

    /// <summary>"2026-12", as in the page address.</summary>
    public string Key => First.ToString("yyyy-MM", CultureInfo.InvariantCulture);

    public static CalendarMonth Of(DateOnly day) => new(day.Year, day.Month);

    /// <summary>The month in the address ("2026-12"), or the one holding <paramref name="today"/>.</summary>
    public static CalendarMonth Parse(string? key, DateOnly today) =>
        DateOnly.TryParseExact(key + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var first)
            ? Of(first)
            : Of(today);

    private static int DaysSinceMonday(DateOnly day) => ((int)day.DayOfWeek + 6) % 7;
}
