namespace MediaRenamer.Core.Files;

/// <summary>Reads lists of file extensions as typed in Settings: ".mkv .mp4", "mkv, mp4" and ".MKV;.mp4" all work.</summary>
public static class ExtensionList
{
    private static readonly char[] Separators = [' ', ',', ';', '\t'];

    /// <summary>The extensions as a set, each with a leading dot, ignoring case.</summary>
    public static IReadOnlySet<string> Parse(string text) =>
        new HashSet<string>(Items(text), StringComparer.OrdinalIgnoreCase);

    /// <summary>Rewrites the list in the standard form: ".mkv .mp4", lower case, without duplicates.</summary>
    public static string Normalize(string text) =>
        string.Join(" ", Items(text).Distinct(StringComparer.OrdinalIgnoreCase));

    /// <summary>A message for the user when an entry isn't a valid extension; null when the list is fine.</summary>
    /// <param name="allowEmpty">An empty list is fine too (the leftover files list).</param>
    public static string? Validate(string text, bool allowEmpty = false)
    {
        var typed = Split(text);
        if (typed.Length == 0 && !allowEmpty)
        {
            return "Add at least one extension, such as .mkv.";
        }

        // The message quotes the entry as typed, not with the dot Items() adds.
        var bad = typed.FirstOrDefault(t => !IsExtension(WithDot(t)));
        return bad is null ? null : $"\"{bad}\" isn't a file extension.";
    }

    private static string[] Split(string text) => text.Split(Separators, StringSplitOptions.RemoveEmptyEntries);

    private static bool IsExtension(string item) => item.Length >= 2 && item[1..].All(char.IsLetterOrDigit);

    private static string WithDot(string item) => item.StartsWith('.') ? item : "." + item;

    private static IEnumerable<string> Items(string text) => Split(text).Select(item => WithDot(item).ToLowerInvariant());
}
