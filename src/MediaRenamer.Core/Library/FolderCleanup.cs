namespace MediaRenamer.Core.Library;

/// <summary>What <see cref="EmptyFolderCleaner"/> did: the folders it removed and the ones it left, with why.</summary>
public sealed record FolderCleanup(IReadOnlyList<string> Deleted, IReadOnlyList<LeftFolder> Left)
{
    public static readonly FolderCleanup None = new([], []);
}
