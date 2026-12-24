namespace MediaRenamer.Core.Integration;

/// <summary>
/// "Rename with Media Renamer" in Explorer's right-click menu (Settings → Windows integration): the registry keys, under
/// the user's <c>HKEY_CURRENT_USER\Software\Classes</c>, for folders, the empty space inside a folder, and each video file
/// type. Each key gets the menu text, the app's icon and a "command" sub-key with the command line.
/// </summary>
public static class ExplorerMenu
{
    /// <summary>The menu entry's text.</summary>
    public const string Text = "Rename with Media Renamer";

    /// <summary>The verb's key name: the app removes only keys with this name.</summary>
    public const string VerbName = "MediaRenamer";

    /// <summary>Right-click on a folder.</summary>
    public const string FolderKey = @"Directory\shell\" + VerbName;

    /// <summary>Right-click on the empty space inside an open folder.</summary>
    public const string FolderBackgroundKey = @"Directory\Background\shell\" + VerbName;

    /// <summary>Per file type, whatever app opens it: <c>SystemFileAssociations\.mkv\shell\MediaRenamer</c>.</summary>
    public const string FileTypesKey = "SystemFileAssociations";

    /// <summary>The keys to write for the app at <paramref name="exePath"/>, with one per video file type.</summary>
    /// <param name="videoExtensions">From Settings → Files (".mkv", ".mp4"…); anything that isn't a plain extension is skipped.</param>
    public static IReadOnlyList<ExplorerMenuKey> Keys(string exePath, IEnumerable<string> videoExtensions)
    {
        var exe = $"\"{exePath}\"";
        var keys = new List<ExplorerMenuKey>
        {
            new(FolderKey, $"{exe} \"%1\""),
            new(FolderBackgroundKey, $"{exe} \"%V\""), // %V: the open folder itself.
        };
        keys.AddRange(videoExtensions
            .Select(e => e.Trim().ToLowerInvariant())
            .Where(IsPlainExtension)
            .Distinct()
            .Order(StringComparer.Ordinal)
            .Select(e => new ExplorerMenuKey($@"{FileTypesKey}\{e}\shell\{VerbName}", $"{exe} \"%1\"")));
        return keys;
    }

    /// <summary>The menu entry's icon: the app's own, from the exe.</summary>
    public static string IconFor(string exePath) => $"{exePath},0";

    /// <summary>".mkv": a dot, then letters and digits only, so it can't name another registry key.</summary>
    private static bool IsPlainExtension(string extension) =>
        extension.Length >= 2 && extension[0] == '.' && extension[1..].All(char.IsAsciiLetterOrDigit);
}
