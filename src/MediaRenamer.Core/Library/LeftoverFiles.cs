namespace MediaRenamer.Core.Library;

/// <summary>
/// Files that don't keep a folder alive once its videos have left: metadata and pictures Jellyfin (or a release) writes
/// next to the videos ("tvshow.nfo", "poster.jpg", "S01E01-thumb.jpg", trickplay ".bif"),
/// notes a download comes with ("RARBG.txt", ".sfv", ".url"), and Windows' "Thumbs.db" and "desktop.ini".
/// The extensions can be changed in Settings; the Windows files always count.
/// </summary>
public static class LeftoverFiles
{
    /// <summary>The extensions a new install starts with, as Settings shows them.</summary>
    public const string DefaultExtensions = ".nfo .jpg .jpeg .png .webp .gif .bmp .tbn .bif .txt .url .sfv .md5 .srr .nzb";

    private static readonly HashSet<string> Names = new(["thumbs.db", "desktop.ini", ".ds_store"], StringComparer.OrdinalIgnoreCase);

    /// <param name="extensions">The leftover extensions from Settings, with a leading dot, ignoring case.</param>
    public static bool IsLeftover(string path, IReadOnlySet<string> extensions)
    {
        var name = Path.GetFileName(path);
        return Names.Contains(name) || extensions.Contains(Path.GetExtension(name));
    }
}
