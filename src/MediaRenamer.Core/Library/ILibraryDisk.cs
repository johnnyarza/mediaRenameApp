namespace MediaRenamer.Core.Library;

/// <summary>What the move planner reads from the disk; a parameter so tests can use a fake library.</summary>
public interface ILibraryDisk
{
    /// <summary>The names of the folders directly inside <paramref name="path"/>; empty when it doesn't exist or can't be read.</summary>
    IReadOnlyList<string> FolderNames(string path);

    bool FileExists(string path);
}
