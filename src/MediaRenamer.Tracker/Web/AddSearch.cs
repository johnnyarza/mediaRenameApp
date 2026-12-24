using System.Text.RegularExpressions;

namespace MediaRenamer.Tracker.Web;

/// <summary>The search box of "Add" on the Library page: a title, with a year at the end if the user typed one.</summary>
public static partial class AddSearch
{
    /// <summary>
    /// "Angel 1999" and "Angel (1999)" give ("Angel", 1999); "1917" stays a title, and so does a year after
    /// <paramref name="latestYear"/> ("Blade Runner 2049").
    /// </summary>
    public static (string Title, int? Year) Parse(string? text, int latestYear)
    {
        var trimmed = text?.Trim() ?? "";
        var match = TrailingYear().Match(trimmed);
        return match.Success && match.Groups["title"].Value.Trim() is { Length: > 0 } title
            && int.Parse(match.Groups["year"].Value, System.Globalization.CultureInfo.InvariantCulture) is var year && year <= latestYear
            ? (title, year)
            : (trimmed, null);
    }

    [GeneratedRegex(@"^(?<title>.*?)[\s,]+\(?(?<year>(19|20)\d{2})\)?$")]
    private static partial Regex TrailingYear();
}
