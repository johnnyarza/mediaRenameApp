using System.Text.RegularExpressions;

namespace MediaRenamer.Core.Parsing;

/// <summary>
/// Reads the show or movie title, season, episode, year and release details from a video file's path.
/// Works on TV release names ("Show.Name.S01E02.1080p.WEB-DL-GRP"), anime fansub names
/// ("[Group] Show - 05 (1080p) [ABCD1234]"), movie names ("Movie (2010)") and tidy library names.
/// Folders help when the file name alone is not enough ("Show\Season 2\05.mkv").
/// </summary>
public static partial class FileNameParser
{
    /// <summary>How many folders above the file are looked at for the season and show.</summary>
    private const int FoldersToRead = 3;

    /// <param name="path">A full path or just a file name. Both \ and / separators work.</param>
    public static ParsedName Parse(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        var parts = path.Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            return new ParsedName();
        }

        var fileName = parts[^1];
        var folders = parts[..^1].Reverse().Take(FoldersToRead).ToList();
        var hints = FolderHints.From(folders);

        var stem = Path.GetFileNameWithoutExtension(fileName);
        var details = new ParsedName
        {
            Extension = Path.GetExtension(fileName).ToLowerInvariant(),
            Resolution = ReleaseTags.FindResolution(stem),
            Version = ReleaseTags.FindVersion(stem),
        };

        var (leadingGroup, rest) = TakeLeadingGroup(stem);
        var text = NameText.NormalizeSeparators(RemoveBrackets(rest));
        var context = new ParseContext(
            AnimeStyle: leadingGroup is not null || HasChecksumTag(rest),
            FolderSeason: hints.Season,
            TechnicalStart: ReleaseTags.TechnicalStart(text));

        details = details with { ReleaseGroup = leadingGroup ?? FindTrailingGroup(text) };

        var episode = EpisodePatterns.Find(text, context);
        return episode is not null
            ? AsEpisode(details, text, episode, hints)
            : AsMovieOrUnknown(details, text, context, hints);
    }

    private static ParsedName AsEpisode(ParsedName details, string text, EpisodeMatch episode, FolderHints hints)
    {
        var (title, year) = NameText.SplitTrailingYear(NameText.Clean(TrailingEpisodeWord().Replace(text[..episode.Index], " ")));
        if (title.Length == 0)
        {
            title = hints.ShowTitle ?? string.Empty;
            year = hints.ShowYear;
        }

        return details with
        {
            Kind = MediaKind.Episode,
            Title = title,
            Year = year,
            Season = episode.Season,
            Episodes = episode.Episodes,
            Numbering = episode.Numbering,
            EpisodeTitle = EpisodeTitleFrom(text[(episode.Index + episode.Length)..]),
            Version = Math.Max(details.Version, episode.Version),
            Confidence = episode.Confidence,
        };
    }

    /// <summary>No episode marker: a title followed by a year is a movie; anything else is unknown.</summary>
    private static ParsedName AsMovieOrUnknown(ParsedName details, string text, ParseContext context, FolderHints hints)
    {
        var head = text[..context.TechnicalStart];

        // The last year that has a title before it: "2001 A Space Odyssey (1968)" → 1968, "Blade Runner 2049 (2017)" → 2017.
        var year = NameText.Years(head).LastOrDefault(y => NameText.Clean(head[..y.Index]).Length > 0);
        if (year is not null)
        {
            var tail = text[(year.Index + year.Length)..];
            return details with
            {
                Kind = MediaKind.Movie,
                Title = NameText.Clean(head[..year.Index]),
                Year = int.Parse(year.Value),
                Edition = MovieExtras.FindEdition(tail),
                Part = MovieExtras.FindPart(tail),
                Confidence = ParseConfidence.High,
            };
        }

        var title = NameText.Clean(head);
        return details with
        {
            Kind = MediaKind.Unknown,
            Title = title.Length > 0 ? title : hints.ShowTitle ?? string.Empty,
            Confidence = ParseConfidence.None,
        };
    }

    /// <summary>Text after the episode marker, up to the technical part: "S01E01 - Pilot 720p" → "Pilot".</summary>
    private static string? EpisodeTitleFrom(string tail)
    {
        var title = NameText.Clean(tail[..ReleaseTags.AnyTagStart(tail)]);
        return title.Length == 0 || EndMarker().IsMatch(title) ? null : title;
    }

    /// <summary>"[SubsPlease] Show - 05" → ("SubsPlease", " Show - 05").</summary>
    private static (string? Group, string Remainder) TakeLeadingGroup(string stem)
    {
        var match = LeadingGroup().Match(stem);
        return match.Success
            ? (match.Groups["group"].Value.Trim(), stem[match.Length..])
            : (null, stem);
    }

    /// <summary>"Show S01E01 1080p WEB h264-NTb" → "NTb". Only when the name has release tags, so "Spider-Man" is left alone.</summary>
    private static string? FindTrailingGroup(string text)
    {
        var match = TrailingGroup().Match(text);
        return match.Success && ReleaseTags.HasAnyTag(text[..match.Index])
            ? match.Groups["group"].Value
            : null;
    }

    /// <summary>
    /// Removes [..], (..) and {..} blocks that hold release info (checksums, 1080p, codecs, IDs), keeping
    /// years as plain words and title parts such as "(US)" or "(The Final Season)".
    /// </summary>
    private static string RemoveBrackets(string text)
    {
        text = SquareBlock().Replace(text, m => YearOrSpace(m.Groups["inner"].Value));
        text = CurlyBlock().Replace(text, " ");
        return RoundBlock().Replace(text, m =>
        {
            var inner = m.Groups["inner"].Value;
            if (IsYear(inner))
            {
                return $" {inner.Trim()} ";
            }

            return ReleaseTags.HasAnyTag(inner) || ReleaseTags.IsChecksum(inner) ? " " : m.Value;
        });
    }

    /// <summary>"Show - 07 (720p) [6EB9D70B]": a checksum tag marks an anime release even when the group was left out.</summary>
    private static bool HasChecksumTag(string text) =>
        SquareBlock().Matches(text).Any(m => ReleaseTags.IsChecksum(m.Groups["inner"].Value));

    private static string YearOrSpace(string inner) => IsYear(inner) ? $" {inner.Trim()} " : " ";

    private static bool IsYear(string text) => YearOnly().IsMatch(text);

    [GeneratedRegex(@"^\s*\[(?<group>[^\]]+)\]")]
    private static partial Regex LeadingGroup();

    [GeneratedRegex(@"-(?<group>[a-z0-9]{2,})\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex TrailingGroup();

    [GeneratedRegex(@"\[(?<inner>[^\]]*)\]")]
    private static partial Regex SquareBlock();

    [GeneratedRegex(@"\((?<inner>[^)]*)\)")]
    private static partial Regex RoundBlock();

    [GeneratedRegex(@"\{[^}]*\}")]
    private static partial Regex CurlyBlock();

    [GeneratedRegex(@"^\s*(?:19|20)\d{2}\s*$")]
    private static partial Regex YearOnly();

    [GeneratedRegex(@"^(?:end|final)$", RegexOptions.IgnoreCase)]
    private static partial Regex EndMarker();

    /// <summary>"Show Episode - 1x01": a stray "Episode" in front of the number isn't part of the title.</summary>
    [GeneratedRegex(@"(?<=\S)\s+(?:episode|ep)[\s._-]*$", RegexOptions.IgnoreCase)]
    private static partial Regex TrailingEpisodeWord();
}
