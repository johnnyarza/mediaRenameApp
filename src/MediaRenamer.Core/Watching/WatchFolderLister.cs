namespace MediaRenamer.Core.Watching;

/// <summary>
/// Lists the video and music files in a watched folder and its subfolders, skipping hidden ones (such as set-aside
/// files).
/// </summary>
public static class WatchFolderLister
{
    /// <summary>The endings download clients add to a file until it is done.</summary>
    public static IReadOnlyList<string> UnfinishedEndings { get; } = [".!qB", ".part", ".crdownload"];

    private static readonly EnumerationOptions Options = new()
    {
        RecurseSubdirectories = true,
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.Hidden | FileAttributes.System,
    };

    /// <remarks>
    /// Unfinished downloads aren't listed as files to hand over: they carry their client's own extension (<c>.!qB</c>,
    /// <c>.part</c>, <c>.crdownload</c>, <c>.tmp</c>) until they are done, and only <paramref name="videoExtensions"/>
    /// and <paramref name="musicExtensions"/> are listed. Unfinished music files are listed as
    /// <see cref="WatchedFile.IsUnfinished"/>, so an album waits for all its tracks. A type in both lists is a video.
    /// </remarks>
    /// <exception cref="IOException">The folder can't be read, for example the NAS is off.</exception>
    public static IReadOnlyList<WatchedFile> List(string folder, IReadOnlySet<string> videoExtensions, IReadOnlySet<string>? musicExtensions = null)
    {
        musicExtensions ??= new HashSet<string>();
        bool IsMusic(string extension) => musicExtensions.Contains(extension) && !videoExtensions.Contains(extension);

        var files = new List<WatchedFile>();
        foreach (var file in new DirectoryInfo(folder).EnumerateFiles("*", Options))
        {
            if (videoExtensions.Contains(file.Extension) || IsMusic(file.Extension))
            {
                files.Add(new WatchedFile(file.FullName, file.Length, file.LastWriteTimeUtc) { IsMusic = IsMusic(file.Extension) });
            }
            else if (UnfinishedEndings.Any(e => file.Name.EndsWith(e, StringComparison.OrdinalIgnoreCase))
                && IsMusic(Path.GetExtension(Path.GetFileNameWithoutExtension(file.Name))))
            {
                files.Add(new WatchedFile(file.FullName, file.Length, file.LastWriteTimeUtc) { IsMusic = true, IsUnfinished = true });
            }
        }

        return files;
    }
}
