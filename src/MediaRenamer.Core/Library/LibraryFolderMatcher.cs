using System.Globalization;
using System.Text.RegularExpressions;
using MediaRenamer.Core.Matching;
using MediaRenamer.Core.Metadata;

namespace MediaRenamer.Core.Library;

/// <summary>
/// Finds a show, movie or season folder that is already in the library, so files go into it instead of a
/// second folder for the same show. Works on folder names only, so it can be tested without a disk.
/// </summary>
public static partial class LibraryFolderMatcher
{
    /// <summary>
    /// The existing folder for a show or movie, best match first: a folder tagged with its TMDB id
    /// ("[tmdbid-1396]", "[tmdbid=1396]", "{tmdb-1396}"), then one named exactly like the new folder, then one with the
    /// same title and the same year (or no year). Folders tagged with another TMDB id never match.
    /// </summary>
    /// <returns>The folder's name, or null when the library has none.</returns>
    /// <param name="otherId">For a show TMDB doesn't have: its TheTVDB or IMDb id, matched instead of <paramref name="tmdbId"/>.</param>
    public static string? FindShowFolder(IEnumerable<string> folderNames, string folderName, int tmdbId, string title, int? year, FolderId? otherId = null)
    {
        var names = folderNames.ToList();
        var tagged = otherId is null ? names.FirstOrDefault(n => IdTag(n) == tmdbId) : names.FirstOrDefault(n => OtherIdTag(n) == otherId);
        if (tagged is not null)
        {
            return tagged;
        }

        var untagged = names.Where(n => IdTag(n) is null).ToList();
        var exact = untagged.FirstOrDefault(n => string.Equals(StripTags(n), folderName, StringComparison.OrdinalIgnoreCase));
        if (exact is not null)
        {
            return exact;
        }

        var key = TitleKey.Of(title);
        return untagged.FirstOrDefault(n =>
        {
            var (nameTitle, nameYear) = SplitYear(StripTags(n));
            return TitleKey.Of(nameTitle) == key && (nameYear is null || nameYear == year);
        });
    }

    /// <summary>
    /// An existing folder that has no id tag of its own, for music: one named exactly <paramref name="folderName"/>, else
    /// one with the same title and the same year (or no year), case and punctuation aside.
    /// </summary>
    /// <returns>The folder's name, or null.</returns>
    public static string? FindNamedFolder(IEnumerable<string> folderNames, string folderName, string title, int? year)
    {
        var names = folderNames.Where(n => IdTag(n) is null && OtherIdTag(n) is null).ToList();
        var exact = names.FirstOrDefault(n => string.Equals(n.Trim(), folderName, StringComparison.OrdinalIgnoreCase));
        if (exact is not null)
        {
            return exact;
        }

        var key = TitleKey.Of(title);
        return key.Length == 0
            ? null
            : names.FirstOrDefault(n =>
            {
                var (nameTitle, nameYear) = SplitYear(n.Trim());
                return TitleKey.Of(nameTitle) == key && (nameYear is null || year is null || nameYear == year);
            });
    }

    /// <summary>The existing folder of a season: "Season 1", "Season 01", "Series 1", "S01", or "Specials" for season 0.</summary>
    /// <returns>The folder's name, or null.</returns>
    public static string? FindSeasonFolder(IEnumerable<string> folderNames, int season) =>
        folderNames.FirstOrDefault(n =>
            (season == 0 && string.Equals(n.Trim(), "Specials", StringComparison.OrdinalIgnoreCase))
            || (SeasonPattern().Match(n.Trim()) is { Success: true } m && int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) == season));

    /// <summary>Whether a folder name is a season folder: "Season 1", "Season 01", "Series 1", "S01" or "Specials".</summary>
    public static bool IsSeasonFolder(string name) =>
        string.Equals(name.Trim(), "Specials", StringComparison.OrdinalIgnoreCase) || SeasonPattern().IsMatch(name.Trim());

    /// <summary>The TMDB id in a folder name tag such as "[tmdbid-1396]", or null.</summary>
    public static int? IdTag(string name) =>
        IdTagPattern().Match(name) is { Success: true } m && int.TryParse(m.Groups[1].Value, CultureInfo.InvariantCulture, out var id) ? id : null;

    /// <summary>A TheTVDB or IMDb id tag such as "[tvdbid-452595]" or "[imdbid-tt33043892]", for a show TMDB doesn't have; or null.</summary>
    public static FolderId? OtherIdTag(string name) =>
        OtherIdTagPattern().Match(name) is { Success: true } m ? new FolderId(m.Groups[1].Value.ToLowerInvariant() + "id", m.Groups[2].Value) : null;

    /// <summary>The folder name without its id tags: "Breaking Bad (2008) [tmdbid-1396]" gives "Breaking Bad (2008)".</summary>
    public static string StripTags(string name) => Spaces().Replace(TagPattern().Replace(name, " "), " ").Trim();

    /// <summary>"Breaking Bad (2008)" gives ("Breaking Bad", 2008); without a year in brackets the year is null.</summary>
    public static (string Title, int? Year) SplitYear(string name) =>
        YearPattern().Match(name) is { Success: true } m
            ? (name[..m.Index].Trim(), int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture))
            : (name, null);

    [GeneratedRegex(@"[\[{]tmdb(?:id)?[-=](\d+)[\]}]", RegexOptions.IgnoreCase)]
    private static partial Regex IdTagPattern();

    [GeneratedRegex(@"[\[{](tvdb|imdb)(?:id)?[-=]([^\]}\s]+)[\]}]", RegexOptions.IgnoreCase)]
    private static partial Regex OtherIdTagPattern();

    [GeneratedRegex(@"\[[^\]]*\]|\{[^}]*\}")]
    private static partial Regex TagPattern();

    [GeneratedRegex(@"\((\d{4})\)\s*$")]
    private static partial Regex YearPattern();

    [GeneratedRegex(@"^(?:(?:season|series)\s*|s)0*(\d{1,3})$", RegexOptions.IgnoreCase)]
    private static partial Regex SeasonPattern();

    [GeneratedRegex(@"\s{2,}")]
    private static partial Regex Spaces();
}
