using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using MediaRenamer.Core.Settings;

namespace MediaRenamer.Core.Naming;

/// <summary>
/// Checks and fills naming templates such as "{Show} - S{Season:00}E{Episode:00} - {Title}".
/// A token is a name in braces, optionally with a zero-padding format after a colon ({Season:00} → "01").
/// </summary>
public static partial class NameTemplate
{
    /// <summary>Returns a message for the user when <paramref name="template"/> can't be used for <paramref name="kind"/>; null when it's fine.</summary>
    public static string? Validate(string template, TemplateKind kind)
    {
        if (string.IsNullOrWhiteSpace(template))
        {
            return "Can't be empty.";
        }

        if (template.IndexOfAny(['\\', '/']) >= 0)
        {
            return "Can't contain \\ or /. Folders have their own templates.";
        }

        var allowed = TemplateTokens.AllowedIn(kind);
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var part in Split(template))
        {
            if (part.Error is not null)
            {
                return part.Error;
            }

            if (part.Token is not { } token)
            {
                continue;
            }

            if (!allowed.Contains(token))
            {
                return $"{{{token}}} can't be used here. Allowed: {string.Join(" ", allowed.Select(t => $"{{{t}}}"))}.";
            }

            if (part.Format is { } format && (!TemplateTokens.Numeric.Contains(token) || !ZerosOnly().IsMatch(format)))
            {
                return $"{{{token}:{format}}}: only numbers take a format, made of zeros, such as {{Season:00}}.";
            }

            used.Add(token);
        }

        var required = TemplateTokens.OneRequiredIn(kind);
        if (!required.Any(used.Contains))
        {
            return required.Count == 1
                ? $"Must include {{{required[0]}}}."
                : $"Must include {string.Join(" or ", required.Select(t => $"{{{t}}}"))}.";
        }

        return null;
    }

    /// <summary>
    /// Fills <paramref name="template"/> with <paramref name="values"/>. Missing values become empty, and the leftovers
    /// ("()", doubled " - ") are tidied away. The result is not yet a safe file name: see <see cref="FileNameSanitizer"/>.
    /// </summary>
    /// <param name="multiEpisodeStyle">How extra episode numbers are written: S01E01-E02 or S01E01E02.</param>
    public static string Render(string template, TemplateValues values, MultiEpisodeStyle multiEpisodeStyle = MultiEpisodeStyle.Range)
    {
        var result = new StringBuilder();

        foreach (var part in Split(template))
        {
            if (part.Token is { } token)
            {
                var marker = MarkerBefore(template, part.Start);
                result.Append(ValueOf(token, part.Format, values, multiEpisodeStyle, marker));
            }
            else
            {
                result.Append(part.Text);
            }
        }

        return Tidy(result.ToString());
    }

    private static string ValueOf(string token, string? format, TemplateValues values, MultiEpisodeStyle style, char marker) =>
        token.ToLowerInvariant() switch
        {
            "show" => values.Show ?? string.Empty,
            "title" => values.Title ?? string.Empty,
            "resolution" => values.Resolution ?? string.Empty,
            "year" => Number(values.Year, format),
            "season" => Number(values.Season, format),
            "absolute" => Number(values.Absolute, format),
            "episode" => Episodes(values.Episodes, format, style, marker),
            "artist" => values.Artist ?? string.Empty,
            "albumartist" => values.AlbumArtist ?? string.Empty,
            "album" => values.Album ?? string.Empty,
            "disc" => Number(values.Disc, format),
            "track" => Number(values.Track, format),
            _ => string.Empty,
        };

    /// <summary>
    /// "01" for one episode; "01-E02" (range) or "01E02E03" (chain) for several. The letter before the token
    /// in the template is repeated, so a Plex-style "e{Episode:00}" gives "01-e02".
    /// </summary>
    private static string Episodes(IReadOnlyList<int> episodes, string? format, MultiEpisodeStyle style, char marker)
    {
        if (episodes.Count == 0)
        {
            return string.Empty;
        }

        var first = Number(episodes[0], format);
        if (episodes.Count == 1)
        {
            return first;
        }

        return style == MultiEpisodeStyle.Range
            ? $"{first}-{marker}{Number(episodes[^1], format)}"
            : first + string.Concat(episodes.Skip(1).Select(e => marker + Number(e, format)));
    }

    private static char MarkerBefore(string template, int tokenStart) =>
        tokenStart > 0 && char.IsLetter(template[tokenStart - 1]) ? template[tokenStart - 1] : 'E';

    private static string Number(int? value, string? format) =>
        value is null ? string.Empty : value.Value.ToString(format ?? "0", CultureInfo.InvariantCulture);

    /// <summary>Removes what empty tokens leave behind: "Show ()" → "Show", "Show -  - Title" → "Show - Title".</summary>
    private static string Tidy(string text)
    {
        text = EmptyBrackets().Replace(text, string.Empty);
        text = RepeatedDashes().Replace(text, " - ");
        text = Spaces().Replace(text, " ");
        return text.Trim(' ', '-', '_');
    }

    /// <summary>Splits a template into literal text and tokens, reporting the first syntax problem.</summary>
    private static IEnumerable<TemplatePart> Split(string template)
    {
        var position = 0;
        while (position < template.Length)
        {
            var open = template.IndexOfAny(['{', '}'], position);
            if (open < 0)
            {
                yield return TemplatePart.Literal(template[position..], position);
                yield break;
            }

            if (open > position)
            {
                yield return TemplatePart.Literal(template[position..open], position);
            }

            if (template[open] == '}')
            {
                yield return TemplatePart.Invalid("A } has no matching {.");
                yield break;
            }

            var close = template.IndexOf('}', open + 1);
            var nextOpen = template.IndexOf('{', open + 1);
            if (close < 0 || (nextOpen >= 0 && nextOpen < close))
            {
                yield return TemplatePart.Invalid("A { has no matching }.");
                yield break;
            }

            var content = template[(open + 1)..close];
            var colon = content.IndexOf(':');
            var name = (colon < 0 ? content : content[..colon]).Trim();
            var format = colon < 0 ? null : content[(colon + 1)..].Trim();

            if (name.Length == 0)
            {
                yield return TemplatePart.Invalid("Empty {} in the template.");
                yield break;
            }

            yield return TemplatePart.ForToken(name, format, open);
            position = close + 1;
        }
    }

    private sealed record TemplatePart(string? Text, string? Token, string? Format, int Start, string? Error)
    {
        public static TemplatePart Literal(string text, int start) => new(text, null, null, start, null);

        public static TemplatePart ForToken(string token, string? format, int start) => new(null, token, format, start, null);

        public static TemplatePart Invalid(string error) => new(null, null, null, 0, error);
    }

    [GeneratedRegex(@"^0+$")]
    private static partial Regex ZerosOnly();

    [GeneratedRegex(@"\(\s*\)|\[\s*\]")]
    private static partial Regex EmptyBrackets();

    [GeneratedRegex(@"(?:\s*-\s*){2,}")]
    private static partial Regex RepeatedDashes();

    [GeneratedRegex(@"\s{2,}")]
    private static partial Regex Spaces();
}
