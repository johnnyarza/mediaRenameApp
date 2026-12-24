using System.Text.RegularExpressions;

namespace MediaRenamer.Core.Parsing;

/// <summary>
/// The edition ("Director's Cut") and part ("CD1", "part2") of a movie file. Only read from the text after the year, so
/// titles such as "Harry Potter and the Deathly Hallows Part 1 (2010)" keep their "Part 1".
/// </summary>
public static partial class MovieExtras
{
    private static readonly (Regex Pattern, string Label)[] Editions =
    [
        (DirectorsCut(), "Director's Cut"),
        (FinalCut(), "Final Cut"),
        (Extended(), "Extended Edition"),
        (Theatrical(), "Theatrical Cut"),
        (Unrated(), "Unrated"),
        (Uncut(), "Uncut"),
        (Ultimate(), "Ultimate Edition"),
        (Special(), "Special Edition"),
        (Collectors(), "Collector's Edition"),
        (Criterion(), "Criterion Collection"),
        (Remastered(), "Remastered"),
        (Imax(), "IMAX"),
    ];

    /// <summary>"Director's Cut", "Extended Edition"…, in the spelling Jellyfin shows as the version name; null when none.</summary>
    public static string? FindEdition(string tail) =>
        Editions.FirstOrDefault(e => e.Pattern.IsMatch(tail)).Label;

    /// <summary>The part number of a movie split over several files ("CD1", "part 2", "disc1"); null when none.</summary>
    public static int? FindPart(string tail) =>
        Part().Match(tail) is { Success: true } match ? int.Parse(match.Groups["n"].Value) : null;

    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    [GeneratedRegex(@"\bdirector'?s\s*cut\b", Options)]
    private static partial Regex DirectorsCut();

    [GeneratedRegex(@"\bfinal\s*cut\b", Options)]
    private static partial Regex FinalCut();

    [GeneratedRegex(@"\bextended\b", Options)]
    private static partial Regex Extended();

    [GeneratedRegex(@"\btheatrical\b", Options)]
    private static partial Regex Theatrical();

    [GeneratedRegex(@"\bunrated\b", Options)]
    private static partial Regex Unrated();

    [GeneratedRegex(@"\buncut\b", Options)]
    private static partial Regex Uncut();

    [GeneratedRegex(@"\bultimate\s*(?:cut|edition)\b", Options)]
    private static partial Regex Ultimate();

    [GeneratedRegex(@"\bspecial\s*edition\b", Options)]
    private static partial Regex Special();

    [GeneratedRegex(@"\bcollector'?s\s*edition\b", Options)]
    private static partial Regex Collectors();

    [GeneratedRegex(@"\bcriterion\b", Options)]
    private static partial Regex Criterion();

    [GeneratedRegex(@"\bremastered\b", Options)]
    private static partial Regex Remastered();

    [GeneratedRegex(@"\bimax\b", Options)]
    private static partial Regex Imax();

    // "dvd" is left out: "DVD5" and "DVD9" are disc formats, not parts.
    [GeneratedRegex(@"(?<![a-z0-9])(?:cd|part|pt|dis[ck])[ ._-]?(?<n>[1-9])(?![0-9])", Options)]
    private static partial Regex Part();
}
