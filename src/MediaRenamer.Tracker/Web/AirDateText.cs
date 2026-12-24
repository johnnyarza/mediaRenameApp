using System.Globalization;

namespace MediaRenamer.Tracker.Web;

/// <summary>Air dates the way people say them (PLAN 10.4): "Today", "Tomorrow", "Sat 9 Jan". Dates only, no time.</summary>
public static class AirDateText
{
    public static string Format(DateOnly? date, DateOnly today) => date switch
    {
        null => "Not announced",
        { } d when d == today => "Today",
        { } d when d == today.AddDays(1) => "Tomorrow",
        { } d when d == today.AddDays(-1) => "Yesterday",
        { } d when Math.Abs(d.DayNumber - today.DayNumber) < 180 => d.ToString("ddd d MMM", CultureInfo.InvariantCulture),
        { } d => d.ToString("d MMM yyyy", CultureInfo.InvariantCulture),
    };

    /// <summary>A day in the Upcoming list: "Tomorrow · Tue 22 Dec", "Sun 3 Jan · in 14 days".</summary>
    public static string DayHeading(DateOnly? date, DateOnly today) => date switch
    {
        null => "Date not announced",
        { } d when d <= today.AddDays(1) => $"{Format(d, today)} · {d.ToString("ddd d MMM", CultureInfo.InvariantCulture)}",
        { } d => $"{Format(d, today)} · in {d.DayNumber - today.DayNumber} days",
    };

    /// <summary>How far off an upcoming episode is: "Tomorrow", "In 20 days"; "Upcoming" when the date isn't known.</summary>
    public static string Until(DateOnly? date, DateOnly today) => date is not { } d || d <= today
        ? "Upcoming"
        : (d.DayNumber - today.DayNumber) switch
        {
            1 => "Tomorrow",
            var days => $"In {days} days",
        };

    /// <summary>"10 min ago", "3 h ago", "2 days ago"; "never" when there is no time.</summary>
    public static string Ago(DateTimeOffset? at, DateTimeOffset now) => at is not { } t
        ? "never"
        : (now - t) switch
        {
            var span when span < TimeSpan.FromMinutes(1) => "just now",
            var span when span < TimeSpan.FromHours(1) => $"{(int)span.TotalMinutes} min ago",
            var span when span < TimeSpan.FromDays(1) => $"{(int)span.TotalHours} h ago",
            var span when span < TimeSpan.FromDays(2) => "yesterday",
            var span => $"{(int)span.TotalDays} days ago",
        };
}
