namespace MediaRenamer.Core.Music;

/// <summary>Picture files that belong to an album folder ("cover.jpg", "folder.jpg"): they move with the album.</summary>
public static class AlbumArt
{
    private static readonly string[] Names = ["cover", "folder", "front", "albumart", "album", "albumartsmall"];

    private static readonly string[] Extensions = [".jpg", ".jpeg", ".png"];

    /// <summary>Whether <paramref name="fileName"/> is album art by its name.</summary>
    public static bool IsAlbumArt(string fileName) =>
        Extensions.Contains(Path.GetExtension(fileName), StringComparer.OrdinalIgnoreCase)
        && Names.Contains(Path.GetFileNameWithoutExtension(fileName), StringComparer.OrdinalIgnoreCase);

    /// <summary>The album art in <paramref name="folder"/>, best first ("cover", then "folder", …); empty when it can't be read.</summary>
    public static IReadOnlyList<string> In(string folder)
    {
        try
        {
            return [.. Directory.EnumerateFiles(folder)
                .Where(f => IsAlbumArt(Path.GetFileName(f)))
                .OrderBy(f => Array.FindIndex(Names, n => string.Equals(n, Path.GetFileNameWithoutExtension(f), StringComparison.OrdinalIgnoreCase)))];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}
