using System.Text.RegularExpressions;

namespace MediaRenamer.Core.Parsing;

/// <summary>
/// The ways a season and episode can be written in a file name, tried from the most explicit
/// (S01E02) to the weakest (a bare number, which is only a guess).
/// </summary>
internal static partial class EpisodePatterns
{
    /// <summary>The largest multi-episode range accepted (S01E01-E20); anything wider is probably not a range.</summary>
    private const int MaxRange = 20;

    /// <param name="text">The name with brackets removed and separators turned into spaces.</param>
    public static EpisodeMatch? Find(string text, ParseContext context) =>
        FindSeasonAndEpisode(text)
        ?? FindSeasonAndEpisodeWords(text)
        ?? FindCrossFormat(text)
        ?? FindSeasonThenDashNumber(text)
        ?? FindSpecial(text, context)
        ?? FindEpisodeWord(text, context)
        ?? FindDashNumber(text, context)
        ?? FindBareNumber(text, context);

    /// <summary>S01E02, s1e2, S01 E02, S01E01E02, S01E01-E03, S01E01-03, S01E05v2.</summary>
    private static EpisodeMatch? FindSeasonAndEpisode(string text)
    {
        var match = SeasonEpisode().Match(text);
        return match.Success
            ? new EpisodeMatch(match.Index, match.Length, Number(match, "season"), Episodes(match),
                EpisodeNumbering.Seasonal, ParseConfidence.High, VersionOf(match))
            : null;
    }

    /// <summary>"Season 1 Episode 2", "Season 1, Ep 2".</summary>
    private static EpisodeMatch? FindSeasonAndEpisodeWords(string text)
    {
        var match = SeasonEpisodeWords().Match(text);
        return match.Success
            ? new EpisodeMatch(match.Index, match.Length, Number(match, "season"), [Number(match, "episode")],
                EpisodeNumbering.Seasonal, ParseConfidence.High)
            : null;
    }

    /// <summary>
    /// 1x02, 4x2, 01x02, 1x02-03, 1x02x03, "6x21 &amp; 6x22". Frame sizes such as 1920x1080 are ignored. "1x07.5" (a recap
    /// between episodes) is only a guess, so it doesn't pass for episode 7.
    /// </summary>
    private static EpisodeMatch? FindCrossFormat(string text)
    {
        var match = CrossFormat().Match(text);
        if (!match.Success)
        {
            return null;
        }

        var season = Number(match, "season");
        var episodes = Episodes(match).ToList();
        var length = match.Length;
        var tail = text[(match.Index + length)..];
        var second = SecondCross().Match(tail);
        if (second.Success && Number(second, "season") == season && Number(second, "episode") > episodes[^1])
        {
            episodes.Add(Number(second, "episode"));
            length += second.Length;
            tail = tail[second.Length..];
        }

        var confidence = HalfEpisode().IsMatch(tail) ? ParseConfidence.Guess : ParseConfidence.High;
        return new EpisodeMatch(match.Index, length, season, episodes, EpisodeNumbering.Seasonal, confidence);
    }

    /// <summary>Anime style with a season: "Show S2 - 05", "Show Season 2 - 05", "Show 2nd Season - 05".</summary>
    private static EpisodeMatch? FindSeasonThenDashNumber(string text)
    {
        var match = SeasonThenDash().Match(text);
        return match.Success
            ? new EpisodeMatch(match.Index, match.Length, Number(match, "season"), [Number(match, "episode")],
                EpisodeNumbering.Seasonal, ParseConfidence.High, VersionOf(match))
            : null;
    }

    /// <summary>
    /// "Show - OVA 1 - Title", "Show - Special 20": a special, so season 0. Only a guess, because TMDB numbers specials in
    /// its own order (OVA 1 is often not S00E01).
    /// </summary>
    private static EpisodeMatch? FindSpecial(string text, ParseContext context)
    {
        var match = Special().Match(text);
        if (!match.Success || match.Index >= context.TechnicalStart || NameText.Clean(text[..match.Index]).Length == 0)
        {
            return null;
        }

        return Seasonal(match, 0, Number(match, "episode"), ParseConfidence.Guess);
    }

    /// <summary>"Episode 5", "Ep05", "E05" with no season in the name: the season comes from the folder, if any.</summary>
    private static EpisodeMatch? FindEpisodeWord(string text, ParseContext context)
    {
        var match = EpisodeWord().Match(text);
        if (!match.Success || match.Index >= context.TechnicalStart || YearFollows(text, match, context))
        {
            return null;
        }

        // "Show - 02 - Episode 2": the dash number comes first and says the same, so it marks where the title ends.
        var episode = Number(match, "episode");
        if (DashNumber().Matches(text[..match.Index]).Any(d => int.Parse(d.Groups["episode"].Value) == episode))
        {
            return null;
        }

        return WithoutSeason(match, [episode], context, highWithoutHints: false);
    }

    /// <summary>
    /// "[Group] Show - 05", "Show - 105v2", "Show - 05 - Title", batches like "[Group] Show - 01-02".
    /// Years ("Show - 2019") are skipped; "Seinfeld - 0101" is read as S01E01.
    /// </summary>
    private static EpisodeMatch? FindDashNumber(string text, ParseContext context)
    {
        // "Show- 05 - Title": the dash stuck to the title is a separator too, when an episode title or nothing follows.
        var matches = DashNumber().Matches(text).Concat(GluedDashNumber().Matches(text)).OrderBy(m => m.Index);
        foreach (var match in matches)
        {
            if (match.Index >= context.TechnicalStart)
            {
                break;
            }

            var digits = match.Groups["episode"].Value;
            if (IsYear(digits) || YearFollows(text, match, context))
            {
                continue;
            }

            // Four digits starting with 0 are season + episode, a common style in older libraries.
            if (!context.AnimeStyle && context.FolderSeason is null && digits.Length == 4 && digits[0] == '0')
            {
                var number = int.Parse(digits);
                return Seasonal(match, number / 100, number % 100, ParseConfidence.Guess);
            }

            // "Show - 05 - Title" and "Show - 51" are the usual anime library style: sure, when nothing else follows.
            return WithoutSeason(match, Episodes(match), context, highWithoutHints: EndsTheName(text, match, context));
        }

        return null;
    }

    /// <summary>True when only an episode title (after " - ") or nothing comes between the number and the release tags.</summary>
    private static bool EndsTheName(string text, Match match, ParseContext context)
    {
        var end = match.Index + match.Length;
        var rest = end < context.TechnicalStart ? text[end..context.TechnicalStart].Trim() : string.Empty;
        return rest.Length == 0 || rest.StartsWith('-');
    }

    /// <summary>
    /// A number on its own: "[Group] Show 05" (anime: absolute), "Show 106" (guess: S01E06),
    /// "05.mkv" inside a "Season 2" folder. The last number before the technical part wins.
    /// </summary>
    private static EpisodeMatch? FindBareNumber(string text, ParseContext context)
    {
        var head = text[..context.TechnicalStart];
        var wholeName = head.Trim();

        // "801 - My ABC's" inside "Season 8": the number in front is season and episode.
        if (context.FolderSeason is { } season && LeadingNumber().Match(head) is { Success: true } leading)
        {
            var value = int.Parse(leading.Groups["number"].Value);
            if (value / 100 == season && value % 100 > 0)
            {
                return Seasonal(leading, season, value % 100, ParseConfidence.High);
            }
        }

        Match? found = null;
        foreach (Match match in BareNumber().Matches(head))
        {
            var isWholeName = match.Value == wholeName;
            var hasTextBefore = NameText.Clean(head[..match.Index]).Length > 0;
            var isSeasonNumber = SeasonWordBefore().IsMatch(head[..match.Index]);
            if ((hasTextBefore || isWholeName) && !isSeasonNumber && !IsYear(match.Groups["number"].Value))
            {
                found = match;
            }
        }

        if (found is null || YearFollows(text, found, context))
        {
            return null;
        }

        var digits = found.Groups["number"].Value;
        var number = int.Parse(digits);

        if (context.AnimeStyle)
        {
            return WithoutSeason(found, [number], context, highWithoutHints: true);
        }

        if (context.FolderSeason is { } folderSeason)
        {
            // "Show 205" inside "Season 2" is S02E05; "05.mkv" inside "Season 2" is S02E05 too.
            if (digits.Length == 3 && number / 100 == folderSeason && number % 100 > 0)
            {
                return Seasonal(found, folderSeason, number % 100, ParseConfidence.High);
            }

            var confidence = found.Value == wholeName ? ParseConfidence.High : ParseConfidence.Guess;
            return Seasonal(found, folderSeason, number, confidence);
        }

        // "Show 106" → S01E06, "Show 1012" → S10E12. Shorter numbers alone are too ambiguous ("Apollo 13").
        if (digits.Length >= 3 && number % 100 > 0)
        {
            return Seasonal(found, number / 100, number % 100, ParseConfidence.Guess);
        }

        return null;
    }

    /// <summary>An episode number with no season in the name: use the folder's season, else treat it as absolute.</summary>
    private static EpisodeMatch WithoutSeason(Match match, IReadOnlyList<int> episodes, ParseContext context, bool highWithoutHints)
    {
        if (context.FolderSeason is { } season)
        {
            return new EpisodeMatch(match.Index, match.Length, season, episodes, EpisodeNumbering.Seasonal, ParseConfidence.High, VersionOf(match));
        }

        var confidence = context.AnimeStyle || highWithoutHints ? ParseConfidence.High : ParseConfidence.Guess;
        return new EpisodeMatch(match.Index, match.Length, null, episodes, EpisodeNumbering.Absolute, confidence, VersionOf(match));
    }

    private static EpisodeMatch Seasonal(Match match, int season, int episode, ParseConfidence confidence) =>
        new(match.Index, match.Length, season, [episode], EpisodeNumbering.Seasonal, confidence, VersionOf(match));

    /// <summary>
    /// First episode plus the "more" part: S01E01E02 lists episodes, S01E01-E03 and S01E01-03 are ranges.
    /// </summary>
    private static IReadOnlyList<int> Episodes(Match match)
    {
        var first = Number(match, "episode");
        var more = match.Groups["more"].Value;
        var extra = Digits().Matches(more).Select(m => int.Parse(m.Value)).ToList();

        if (extra.Count == 1 && more.Contains('-') && extra[0] > first && extra[0] - first <= MaxRange)
        {
            return Enumerable.Range(first, extra[0] - first + 1).ToList();
        }

        return [first, .. extra];
    }

    /// <summary>A year after the number means a movie title with a number in it ("Fahrenheit 451 (2018)").</summary>
    private static bool YearFollows(string text, Match match, ParseContext context)
    {
        var end = match.Index + match.Length;
        return NameText.Years(text).Any(year => year.Index >= end && year.Index < context.TechnicalStart);
    }

    private static bool IsYear(string digits) =>
        digits.Length == 4 && digits[..2] is "19" or "20";

    private static int Number(Match match, string group) => int.Parse(match.Groups[group].Value);

    private static int VersionOf(Match match) =>
        match.Groups["version"].Success ? int.Parse(match.Groups["version"].Value) : 1;

    [GeneratedRegex(
        @"(?<![a-z0-9])s(?<season>\d{1,3})[ ._-]?e(?<episode>\d{1,4})(?<more>(?:-?e\d{1,4}|-\d{1,4}(?![\dp]))*)(?:v(?<version>\d)(?![a-z0-9]))?",
        RegexOptions.IgnoreCase)]
    private static partial Regex SeasonEpisode();

    [GeneratedRegex(
        @"(?<![a-z0-9])season[ ._-]*(?<season>\d{1,3})[ ._,-]*(?:episode|ep)[ ._-]*(?<episode>\d{1,4})(?![\dp])",
        RegexOptions.IgnoreCase)]
    private static partial Regex SeasonEpisodeWords();

    [GeneratedRegex(
        @"(?<![a-z0-9])(?<season>\d{1,2})x(?<episode>\d{1,3})(?<more>(?:[x-]\d{2,3}(?![\dp]))*)(?!\d)",
        RegexOptions.IgnoreCase)]
    private static partial Regex CrossFormat();

    [GeneratedRegex(
        @"(?<![a-z0-9])(?:s(?<season>\d{1,2})|season[ ._]*(?<season>\d{1,2})|(?<season>\d{1,2})(?:st|nd|rd|th)[ ._]+season)[ ._]+-[ ._]+(?<episode>\d{1,4})(?:v(?<version>\d))?(?![\dp])",
        RegexOptions.IgnoreCase)]
    private static partial Regex SeasonThenDash();

    [GeneratedRegex(
        @"(?<![a-z0-9])(?:episode|ep|e)[ ._-]?(?<episode>\d{1,4})(?:v(?<version>\d))?(?![a-z0-9])",
        RegexOptions.IgnoreCase)]
    private static partial Regex EpisodeWord();

    [GeneratedRegex(
        @"(?<=\s)-\s?(?<episode>\d{1,4})(?<more>-\d{1,4}(?![\dp]))?(?:v(?<version>\d))?(?![a-z0-9]|\.\d)",
        RegexOptions.IgnoreCase)]
    private static partial Regex DashNumber();

    [GeneratedRegex(
        @"(?<![a-z0-9.])(?<number>\d{1,4})(?:v(?<version>\d))?(?![a-z0-9]|\.\d)",
        RegexOptions.IgnoreCase)]
    private static partial Regex BareNumber();

    [GeneratedRegex(
        @"(?<=[a-z!?])-\s(?<episode>\d{1,4})(?:v(?<version>\d))?(?=\s+-\s|\s*$)",
        RegexOptions.IgnoreCase)]
    private static partial Regex GluedDashNumber();

    [GeneratedRegex(
        @"(?<![a-z0-9])(?:ova|oad|special)(?:[ ._]*-?[ ._]*)(?<episode>\d{1,3})(?![\dp])",
        RegexOptions.IgnoreCase)]
    private static partial Regex Special();

    [GeneratedRegex(@"^\s*(?<number>\d{3,4})(?![a-z0-9]|\.\d)", RegexOptions.IgnoreCase)]
    private static partial Regex LeadingNumber();

    [GeneratedRegex(@"\bseason\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex SeasonWordBefore();

    [GeneratedRegex(@"^\s*&\s*(?<season>\d{1,2})x(?<episode>\d{1,3})(?!\d)", RegexOptions.IgnoreCase)]
    private static partial Regex SecondCross();

    [GeneratedRegex(@"^\.5(?!\d)")]
    private static partial Regex HalfEpisode();

    [GeneratedRegex(@"\d+")]
    private static partial Regex Digits();
}
