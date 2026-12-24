namespace MediaRenamer.Core.Files;

/// <summary>
/// Turns what the user dropped or picked (files and folders) into a list of video files.
/// </summary>
public static class MediaFileCollector
{
    public static IReadOnlySet<string> DefaultVideoExtensions { get; } =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".mkv", ".mp4", ".avi", ".m4v", ".ts" };

    /// <summary>
    /// Returns the full paths of the video files among <paramref name="paths"/>, looking inside folders.
    /// Duplicates are removed. Hidden and system files are skipped, and so are folders that can't be read.
    /// </summary>
    /// <exception cref="DirectoryNotFoundException">A folder disappeared while it was being read (for example a network share went offline).</exception>
    public static IReadOnlyList<string> Collect(
        IEnumerable<string> paths,
        bool includeSubfolders,
        IReadOnlySet<string>? videoExtensions = null)
    {
        videoExtensions ??= DefaultVideoExtensions;

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<string>();

        void AddIfVideo(string file)
        {
            if (videoExtensions.Contains(Path.GetExtension(file)))
            {
                var fullPath = Path.GetFullPath(file);
                if (seen.Add(fullPath))
                {
                    result.Add(fullPath);
                }
            }
        }

        var options = new EnumerationOptions
        {
            RecurseSubdirectories = includeSubfolders,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.Hidden | FileAttributes.System,
        };

        foreach (var path in paths)
        {
            if (File.Exists(path))
            {
                AddIfVideo(path);
            }
            else if (Directory.Exists(path))
            {
                foreach (var file in Directory.EnumerateFiles(path, "*", options))
                {
                    AddIfVideo(file);
                }
            }
        }

        result.Sort(NaturalComparer.Instance);
        return result;
    }
}
