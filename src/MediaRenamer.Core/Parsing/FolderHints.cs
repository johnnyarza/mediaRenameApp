using System.Text.RegularExpressions;

namespace MediaRenamer.Core.Parsing;

/// <summary>
/// What the folders around a file say: a "Season 2" folder gives the season, and the folder above it
/// gives the show ("Severance (2022) [tmdbid-95396]\Season 2\S02E05.mkv").
/// </summary>
internal sealed partial record FolderHints(int? Season, string? ShowTitle, int? ShowYear)
{
    public static readonly FolderHints None = new(null, null, null);

    /// <param name="folders">Folder names, nearest to the file first.</param>
    public static FolderHints From(IReadOnlyList<string> folders)
    {
        if (folders.Count == 0)
        {
            return None;
        }

        int? season = SeasonOf(folders[0]);
        var showFolder = season is null ? folders[0] : folders.Count > 1 ? folders[1] : null;

        if (showFolder is null || showFolder.EndsWith(':'))
        {
            return new FolderHints(season, null, null);
        }

        var (title, year, folderSeason) = ReadShowFolder(showFolder);
        return new FolderHints(season ?? folderSeason, title.Length > 0 ? title : null, year);
    }

    /// <summary>"Season 2", "Season 02", "S2", "Series 3" → the number; "Specials" → 0; anything else → null.</summary>
    private static int? SeasonOf(string folder)
    {
        var match = SeasonFolder().Match(folder.Trim());
        if (!match.Success)
        {
            return null;
        }

        return match.Groups["number"].Success ? int.Parse(match.Groups["number"].Value) : 0;
    }

    /// <summary>
    /// Cleans a show folder name. Library folders ("Show (2019) [tmdbid-123]") and release folders
    /// ("Show.Name.S02.1080p.WEB-DL") both work; a season found in a release folder is returned too.
    /// </summary>
    private static (string Title, int? Year, int? Season) ReadShowFolder(string folder)
    {
        var text = Brackets().Replace(folder, " ");
        text = NameText.NormalizeSeparators(text);

        int? season = null;
        var marker = SeasonMarker().Match(text);
        if (marker.Success)
        {
            season = int.Parse(marker.Groups["number"].Value);
            text = text[..marker.Index];
        }

        text = text[..ReleaseTags.TechnicalStart(text)];
        var (title, year) = NameText.SplitTrailingYear(NameText.Clean(text));
        return (title, year, season);
    }

    [GeneratedRegex(@"^(?:(?:season|series)[\s._-]*(?<number>\d{1,3})|s(?<number>\d{1,2})|specials?)$", RegexOptions.IgnoreCase)]
    private static partial Regex SeasonFolder();

    [GeneratedRegex(@"\[[^\]]*\]|\{[^}]*\}")]
    private static partial Regex Brackets();

    [GeneratedRegex(@"(?<![a-z0-9])(?:s(?<number>\d{1,2})(?:e\d{1,4})?|season\s*(?<number>\d{1,3}))(?![a-z0-9])", RegexOptions.IgnoreCase)]
    private static partial Regex SeasonMarker();
}
