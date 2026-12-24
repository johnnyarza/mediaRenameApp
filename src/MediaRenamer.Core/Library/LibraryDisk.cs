namespace MediaRenamer.Core.Library;

/// <summary>The real disk. Folder lists are kept for the life of the object, so a network share is read once per folder.</summary>
public sealed class LibraryDisk : ILibraryDisk
{
    private readonly Dictionary<string, IReadOnlyList<string>> _folders = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<string> FolderNames(string path)
    {
        if (!_folders.TryGetValue(path, out var names))
        {
            try
            {
                names = Directory.Exists(path)
                    ? [.. Directory.EnumerateDirectories(path).Select(Path.GetFileName).OfType<string>()]
                    : [];
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                names = [];
            }

            _folders[path] = names;
        }

        return names;
    }

    public bool FileExists(string path) => File.Exists(path);
}
