using System.Text;
using System.Text.RegularExpressions;

namespace MediaRenamer.Core.Naming;

/// <summary>Turns any text into a name Windows accepts for a file or folder.</summary>
public static partial class FileNameSanitizer
{
    /// <summary>Longest name produced, leaving room for the extension and a language tag (".en.srt") within Windows' 255.</summary>
    public const int MaxLength = 200;

    private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    /// <summary>
    /// Replaces or removes characters Windows doesn't allow (: ? * " &lt; &gt; | / \), trims trailing dots and spaces,
    /// avoids reserved names such as CON, and shortens very long names.
    /// </summary>
    /// <param name="colonReplacement">What ":" becomes; " -" turns "Mission: Impossible" into "Mission - Impossible".</param>
    public static string Sanitize(string name, string colonReplacement = " -")
    {
        // The replacement keeps its spaces (" -"); only characters Windows refuses are dropped from it.
        var safeColon = Replace(colonReplacement, string.Empty);
        var result = Spaces().Replace(Replace(name, safeColon), " ").Trim().TrimEnd('.', ' ');

        if (result.Length > MaxLength)
        {
            result = result[..MaxLength].TrimEnd(' ', '.');
        }

        var stem = result.Split('.')[0].TrimEnd();
        if (ReservedNames.Contains(stem))
        {
            result = stem + "_" + result[stem.Length..];
        }

        return result.Length == 0 ? "_" : result;
    }

    private static string Replace(string text, string colonReplacement)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            switch (c)
            {
                case ':':
                    builder.Append(colonReplacement);
                    break;
                case '"':
                    builder.Append('\'');
                    break;
                case '/' or '\\' or '|':
                    builder.Append('-');
                    break;
                case '?' or '*' or '<' or '>':
                    break;
                default:
                    if (!char.IsControl(c))
                    {
                        builder.Append(c);
                    }

                    break;
            }
        }

        return builder.ToString();
    }

    [GeneratedRegex(@"\s{2,}")]
    private static partial Regex Spaces();
}
