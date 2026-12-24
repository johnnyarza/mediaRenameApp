using System.IO;
using MediaRenamer.Core.Music;
using MediaRenamer.Core.Parsing;
using MediaRenamer.Core.Renaming;

namespace MediaRenamer.App.Features.Rename;

/// <summary>One video or music file in the rename list, with what its name (or, for music, its tags) was read as.</summary>
/// <param name="Sidecars">Its subtitles and .nfo, found when the file was added; renamed along with it.</param>
/// <param name="Music">For a music file: its tags, which name it; null for a video.</param>
public sealed record FileItem(string FullPath, IReadOnlyList<SidecarFile> Sidecars, MusicTags? Music = null)
{
    public bool IsMusic => Music is not null;

    public string Name => Path.GetFileName(FullPath);

    public string Folder => Path.GetDirectoryName(FullPath) ?? string.Empty;

    public ParsedName Parsed { get; } = FileNameParser.Parse(FullPath);

    /// <summary>What the parser read, in one line: "Severance (2022) · S02E05", "Inception (2010) · Movie".</summary>
    public string ParsedSummary => Music is { } tags ? DescribeTags(tags) : Describe(Parsed);

    /// <summary>The parser guessed (for example "106" read as S01E06): the user should check this row.</summary>
    public bool NeedsCheck => !IsMusic && Parsed.Confidence == ParseConfidence.Guess;

    /// <summary>Neither an episode number nor a movie year was found.</summary>
    public bool IsUnrecognized => !IsMusic && Parsed.Kind == MediaKind.Unknown;

    /// <summary>"Radiohead · OK Computer · 2 Paranoid Android", or "No tags".</summary>
    private static string DescribeTags(MusicTags tags)
    {
        var parts = new[] { tags.Artist, tags.Album, string.Join(" ", new[] { tags.Track?.ToString(System.Globalization.CultureInfo.InvariantCulture), tags.Title }.OfType<string>()) }
            .Where(p => !string.IsNullOrEmpty(p))
            .ToList();
        return parts.Count == 0 ? "No tags" : string.Join(" · ", parts);
    }

    private static string Describe(ParsedName parsed)
    {
        var title = parsed.Title.Length == 0 ? "Unknown title" : parsed.Title;
        if (parsed.Year is { } year)
        {
            title += $" ({year})";
        }

        return parsed.Kind switch
        {
            MediaKind.Episode when parsed.Numbering == EpisodeNumbering.Seasonal =>
                $"{title} · S{parsed.Season:00}" + string.Join("-", parsed.Episodes.Select(e => $"E{e:00}")),
            MediaKind.Episode =>
                $"{title} · Episode {string.Join("-", parsed.Episodes)} (absolute)",
            MediaKind.Movie => $"{title} · Movie",
            _ => parsed.Title.Length == 0 ? "Not recognized" : parsed.Title,
        };
    }
}
