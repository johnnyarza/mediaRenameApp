namespace MediaRenamer.Core.Renaming;

/// <summary>
/// Marks what changed between an old and a new name, word by word, for History's Before | After columns:
/// "Show - 2x01.mkv" → "Show - S02E01 - Pilot.mkv" marks "2x01" and "S02E01 - Pilot".
/// </summary>
public static class NameDiff
{
    /// <summary>The parts of each name, the ones only it has marked <see cref="DiffPart.Changed"/>.</summary>
    public static (IReadOnlyList<DiffPart> Before, IReadOnlyList<DiffPart> After) Compare(string before, string after)
    {
        var a = Tokens(before);
        var b = Tokens(after);

        // Longest common subsequence of tokens (names are short: a table is fine).
        var lcs = new int[a.Count + 1, b.Count + 1];
        for (var i = a.Count - 1; i >= 0; i--)
        {
            for (var j = b.Count - 1; j >= 0; j--)
            {
                lcs[i, j] = string.Equals(a[i], b[j], StringComparison.Ordinal)
                    ? lcs[i + 1, j + 1] + 1
                    : Math.Max(lcs[i + 1, j], lcs[i, j + 1]);
            }
        }

        var keptA = new bool[a.Count];
        var keptB = new bool[b.Count];
        for (int i = 0, j = 0; i < a.Count && j < b.Count;)
        {
            if (string.Equals(a[i], b[j], StringComparison.Ordinal))
            {
                keptA[i++] = true;
                keptB[j++] = true;
            }
            else if (lcs[i + 1, j] >= lcs[i, j + 1])
            {
                i++;
            }
            else
            {
                j++;
            }
        }

        return (Parts(a, keptA), Parts(b, keptB));
    }

    /// <summary>The last two folders of a path, the way the library is read: "Animes › Frieren".</summary>
    public static string ShortFolder(string? folder)
    {
        if (string.IsNullOrEmpty(folder))
        {
            return string.Empty;
        }

        var names = folder.TrimEnd('\\', '/').Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries);
        return string.Join(" › ", names.Skip(Math.Max(0, names.Length - 2)));
    }

    /// <summary>Runs of letters and digits, and each other character on its own.</summary>
    private static List<string> Tokens(string text)
    {
        var tokens = new List<string>();
        var start = 0;
        for (var i = 1; i <= text.Length; i++)
        {
            if (i == text.Length || !(char.IsLetterOrDigit(text[i]) && char.IsLetterOrDigit(text[i - 1])))
            {
                tokens.Add(text[start..i]);
                start = i;
            }
        }

        return tokens;
    }

    private static List<DiffPart> Parts(List<string> tokens, bool[] kept)
    {
        // Spaces and dashes kept between two changes are marked with them, so "S02E01 - Pilot" is one mark, not three.
        var changed = kept.Select(k => !k).ToArray();
        for (var i = 0; i < tokens.Count; i++)
        {
            if (changed[i])
            {
                continue;
            }

            var end = i;
            while (end < tokens.Count && !changed[end] && IsSeparator(tokens[end]))
            {
                end++;
            }

            if (end > i && i > 0 && changed[i - 1] && end < tokens.Count && changed[end])
            {
                for (var k = i; k < end; k++)
                {
                    changed[k] = true;
                }
            }

            i = Math.Max(i, end - 1);
        }

        var parts = new List<DiffPart>();
        for (var i = 0; i < tokens.Count; i++)
        {
            if (parts.Count > 0 && parts[^1].Changed == changed[i])
            {
                parts[^1] = parts[^1] with { Text = parts[^1].Text + tokens[i] };
            }
            else
            {
                parts.Add(new DiffPart(tokens[i], changed[i]));
            }
        }

        return parts;
    }

    private static bool IsSeparator(string token) => token.All(c => !char.IsLetterOrDigit(c));
}
