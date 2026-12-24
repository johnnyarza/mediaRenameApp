using System.Text.RegularExpressions;

namespace MediaRenamer.Core.Parsing;

/// <summary>Small text clean-up steps shared by the parser and the folder hints.</summary>
internal static partial class NameText
{
    private const string TrimCharacters = " -_.,;:~+([{";

    /// <summary>
    /// Turns dots and underscores used as word separators into spaces ("Mr.Robot.S01E01" → "Mr Robot S01E01").
    /// Names that already use spaces keep their dots ("Mr. Robot - S01E01").
    /// </summary>
    public static string NormalizeSeparators(string text)
    {
        var spaces = text.Count(c => c == ' ');
        var underscores = text.Count(c => c == '_');

        if (underscores > spaces)
        {
            text = text.Replace('_', ' ');
            spaces = text.Count(c => c == ' ');
        }

        var dots = text.Count(c => c == '.');
        if (dots >= 2 && dots > spaces)
        {
            text = text.Replace('.', ' ');
        }

        return text;
    }

    /// <summary>Collapses spaces and trims separators from both ends ("  Show Name - " → "Show Name").</summary>
    public static string Clean(string text)
    {
        text = EmptyBrackets().Replace(text, " ");
        text = Whitespace().Replace(text, " ");
        return text.Trim(TrimCharacters.ToCharArray());
    }

    /// <summary>Splits a trailing year off a title: "Doctor Who 2005" → ("Doctor Who", 2005). A title that is only a year stays as it is.</summary>
    public static (string Title, int? Year) SplitTrailingYear(string title)
    {
        var match = TrailingYear().Match(title);
        if (!match.Success)
        {
            return (title, null);
        }

        var rest = Clean(match.Groups["title"].Value);
        var year = int.Parse(match.Groups["year"].Value);
        return rest.Length == 0 || !IsPlausibleYear(year) ? (title, null) : (rest, year);
    }

    /// <summary>
    /// Finds a year standing on its own: not part of a longer number or word, and not further ahead than a release can be
    /// ("Maou 2099" is a title).
    /// </summary>
    public static IEnumerable<Match> Years(string text) =>
        Year().Matches(text).Where(m => IsPlausibleYear(int.Parse(m.Value)));

    /// <summary>1900 up to two years from now: announced shows and movies can carry next year's date.</summary>
    public static bool IsPlausibleYear(int year) => year >= 1900 && year <= DateTime.Today.Year + 2;

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    [GeneratedRegex(@"\(\s*\)|\[\s*\]")]
    private static partial Regex EmptyBrackets();

    [GeneratedRegex(@"^(?<title>.+?)[\s._-]*\(?(?<year>19\d{2}|20\d{2})\)?$")]
    private static partial Regex TrailingYear();

    [GeneratedRegex(@"(?<![a-z0-9])(?:19\d{2}|20\d{2})(?![a-z0-9])", RegexOptions.IgnoreCase)]
    private static partial Regex Year();
}
