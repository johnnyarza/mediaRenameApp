using System.Text.RegularExpressions;

namespace MediaRenamer.Core.Parsing;

/// <summary>
/// Recognizes the technical words in release names (1080p, WEB-DL, x264, REPACK…),
/// which are never part of a title.
/// </summary>
internal static partial class ReleaseTags
{
    /// <summary>Finds the resolution anywhere in the name and returns it as "1080p", "2160p"…</summary>
    public static string? FindResolution(string name)
    {
        var match = Resolution().Match(name);
        if (match.Success)
        {
            return match.Groups["lines"].Value + "p";
        }

        match = FrameSize().Match(name);
        if (match.Success)
        {
            return match.Groups["lines"].Value + "p";
        }

        return UltraHd().IsMatch(name) ? "2160p" : null;
    }

    /// <summary>1, or the highest version found: "05v2" and "[v2]" give 2, REPACK and PROPER give 2, REPACK2 gives 3.</summary>
    public static int FindVersion(string name)
    {
        var version = 1;

        foreach (Match match in VersionSuffix().Matches(name))
        {
            version = Math.Max(version, int.Parse(match.Groups["version"].Value));
        }

        foreach (Match match in Repack().Matches(name))
        {
            var number = match.Groups["number"].Success ? int.Parse(match.Groups["number"].Value) : 1;
            version = Math.Max(version, number + 1);
        }

        return version;
    }

    /// <summary>
    /// Where the technical part of a release name starts (first resolution, source or codec), or the text length.
    /// Only words that never appear in titles count, so "Charlotte's Web" is not cut at "Web".
    /// </summary>
    public static int TechnicalStart(string text)
    {
        var match = StrongTag().Match(text);
        return match.Success ? match.Index : text.Length;
    }

    /// <summary>Like <see cref="TechnicalStart"/>, but also stops at weaker tags (WEB, AMZN, REPACK…). Used after the episode number.</summary>
    public static int AnyTagStart(string text)
    {
        var match = AnyTag().Match(text);
        return match.Success ? match.Index : text.Length;
    }

    /// <summary>True when bracket contents are only technical info ("1080p", "HEVC x265 10bit", "BD 1080p FLAC").</summary>
    public static bool HasAnyTag(string text) => AnyTag().IsMatch(text);

    /// <summary>An 8-digit hex checksum such as "[A1B2C3D4]".</summary>
    public static bool IsChecksum(string text) => Checksum().IsMatch(text);

    [GeneratedRegex(@"(?<![a-z0-9])(?<lines>2160|1080|720|576|480)[pi](?![a-z0-9])", RegexOptions.IgnoreCase)]
    private static partial Regex Resolution();

    [GeneratedRegex(@"(?<!\d)\d{3,4}x(?<lines>2160|1080|720|576|480)(?!\d)", RegexOptions.IgnoreCase)]
    private static partial Regex FrameSize();

    [GeneratedRegex(@"(?<![a-z0-9])(?:4k|uhd)(?![a-z0-9])", RegexOptions.IgnoreCase)]
    private static partial Regex UltraHd();

    [GeneratedRegex(@"(?:(?<=\d)|(?<![a-z0-9]))v(?<version>[2-9])(?![a-z0-9])", RegexOptions.IgnoreCase)]
    private static partial Regex VersionSuffix();

    [GeneratedRegex(@"(?<![a-z0-9])(?:repack|proper)(?<number>\d)?(?![a-z0-9])", RegexOptions.IgnoreCase)]
    private static partial Regex Repack();

    [GeneratedRegex(@"^[0-9a-f]{8}$", RegexOptions.IgnoreCase)]
    private static partial Regex Checksum();

    [GeneratedRegex(
        @"(?<![a-z0-9])(?:2160p|1080[pi]|720p|576p|480p|4k|uhd|web[ -]?dl|web[ -]?rip|hdtv|pdtv|blu[ -]?ray|bdrip|brrip|dvdrip|hdrip|remux|[xh] ?26[45]|hevc|xvid|divx|\d{1,2} ?bit|aac\d|e?ac3|dts|ddp\d?|truehd)(?![a-z0-9])",
        RegexOptions.IgnoreCase)]
    private static partial Regex StrongTag();

    [GeneratedRegex(
        @"(?<![a-z0-9])(?:2160p|1080[pi]|720p|576p|480p|4k|uhd|web[ -]?dl|web[ -]?rip|web|hdtv|pdtv|sdtv|blu[ -]?ray|bdrip|brrip|bd|dvdrip|dvd|hdrip|remux|[xh] ?26[45]|hevc|avc|xvid|divx|\d{1,2} ?bit|aac(?:\d)?|e?ac3|dts(?:-hd)?|ddp?\d?|truehd|atmos|flac|opus|hdr(?:10)?|sdr|proper|repack\d?|internal|multi|dual[ -]audio|multi[ -]?subs?|subbed|dubbed|amzn|nf|dsnp|hmax|atvp|hulu|extended|unrated|uncut|remastered|imax|german|french|truefrench|ita|spanish|latino|castellano|vostfr|nordic|dl)(?![a-z0-9])",
        RegexOptions.IgnoreCase)]
    private static partial Regex AnyTag();
}
