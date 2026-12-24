using System.Text.RegularExpressions;
using MediaRenamer.Core.Matching;

namespace MediaRenamer.Core.Music;

/// <summary>Which music files make one album on the Rename screen.</summary>
public static partial class AlbumGrouping
{
    /// <summary>Start of the key of an album group.</summary>
    public const string KeyPrefix = "album:";

    /// <summary>
    /// The album group of a file: by album artist and album; without an album artist (a compilation tagged by track
    /// artist only), by the album's folder and album, so its tracks stay together. Files without an album name are
    /// grouped by folder, except a song on its own ("Artist - Title" without a track number), which is looked up alone.
    /// </summary>
    public static string KeyFor(string path, MusicTags tags)
    {
        if (AlbumMatcher.SongQueryFor((path, tags)) is not null)
        {
            return $"{KeyPrefix}song:{path.ToLowerInvariant()}";
        }

        var album = TitleKey.Of(tags.Album ?? string.Empty);
        return tags.AlbumArtist is { } albumArtist && album.Length > 0
            ? $"{KeyPrefix}{TitleKey.Of(albumArtist)}:{album}"
            : $"{KeyPrefix}@{AlbumFolder(path).ToLowerInvariant()}:{album}";
    }

    /// <summary>The folder of the whole album: the file's folder, or the one above a "CD1" / "Disc 2" folder.</summary>
    public static string AlbumFolder(string path)
    {
        var folder = Path.GetDirectoryName(path) ?? string.Empty;
        return DiscFolder().IsMatch(Path.GetFileName(folder)) ? Path.GetDirectoryName(folder) ?? folder : folder;
    }

    /// <summary>"CD1", "CD 2", "Disc 1", "Disk 02".</summary>
    public static bool IsDiscFolder(string name) => DiscFolder().IsMatch(name);

    [GeneratedRegex(@"^\s*(?:cd|dis[ck])\s*\d{1,2}\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex DiscFolder();
}
