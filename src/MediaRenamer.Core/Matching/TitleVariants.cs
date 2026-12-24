using System.Text.RegularExpressions;

namespace MediaRenamer.Core.Matching;

/// <summary>Other spellings of a title to search for: "and" for "&amp;" (and back), and the title without punctuation.</summary>
public static partial class TitleVariants
{
    /// <returns>The title itself first, then its other spellings, without repeats.</returns>
    public static IReadOnlyList<string> For(string title)
    {
        title = Spaces().Replace(title, " ").Trim();
        var variants = new List<string> { title };
        Add(variants, Ampersand().Replace(title, " and "));
        Add(variants, WordAnd().Replace(title, " & "));
        Add(variants, Spaces().Replace(Punctuation().Replace(title, " "), " ").Trim());
        return variants;
    }

    private static void Add(List<string> variants, string variant)
    {
        variant = Spaces().Replace(variant, " ").Trim();
        if (variant.Length > 0 && !variants.Contains(variant, StringComparer.OrdinalIgnoreCase))
        {
            variants.Add(variant);
        }
    }

    [GeneratedRegex(@"\s*&\s*")]
    private static partial Regex Ampersand();

    [GeneratedRegex(@"\s+and\s+", RegexOptions.IgnoreCase)]
    private static partial Regex WordAnd();

    [GeneratedRegex(@"[^\p{L}\p{N}'’&\s]+")]
    private static partial Regex Punctuation();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
