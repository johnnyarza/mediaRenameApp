using System.Globalization;
using System.Text;

namespace MediaRenamer.Core.Matching;

/// <summary>
/// Reduces a title to a form for comparing: "The Office (U.S.)" and "the.office.u.s" both give "office u s".
/// Lower case, no accents, "&amp;" read as "and", punctuation as spaces, and no leading "the".
/// </summary>
public static class TitleKey
{
    public static string Of(string? title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(title.Length);
        foreach (var c in title.Replace("&", " and ").Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark || c is '\'' or '’')
            {
                continue;
            }

            builder.Append(char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : ' ');
        }

        var words = builder.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var start = words.Length > 1 && words[0] == "the" ? 1 : 0;
        return string.Join(' ', words[start..]);
    }

    /// <summary>
    /// Whether <paramref name="shortKey"/> looks like a short form of <paramref name="longKey"/> (both from <see cref="Of"/>):
    /// its initials ("bb" for "breaking bad") or its first words ("star trek" for "star trek discovery").
    /// </summary>
    public static bool IsShortFormOf(string shortKey, string longKey)
    {
        if (shortKey.Length < 2 || shortKey.Length >= longKey.Length)
        {
            return false;
        }

        var words = longKey.Split(' ');
        var initials = string.Concat(words.Select(w => w[0]));
        return shortKey == initials || longKey.StartsWith(shortKey + " ", StringComparison.Ordinal);
    }
}
