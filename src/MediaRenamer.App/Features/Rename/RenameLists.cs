namespace MediaRenamer.App.Features.Rename;

/// <summary>
/// The Rename and Watch folder lists, which know of each other: one renames at a time (they share the history and the
/// folder clean-up), and a file is in only one of them.
/// </summary>
public sealed class RenameLists
{
    private readonly List<RenameViewModel> _lists = [];

    internal void Add(RenameViewModel list) => _lists.Add(list);

    /// <summary>Whether any list is renaming or moving right now (an update waits for it).</summary>
    public bool AnyRenaming => _lists.Any(l => l.IsRenaming);

    /// <summary>Whether another list is renaming or moving right now.</summary>
    internal bool OthersRenaming(RenameViewModel list) => _lists.Any(l => l != list && l.IsRenaming);

    /// <summary>The files in the other lists.</summary>
    internal IEnumerable<string> PathsElsewhere(RenameViewModel list) =>
        _lists.Where(l => l != list).SelectMany(l => l.Rows.Select(r => r.Item.FullPath));

    /// <summary>A list started or finished renaming: the others' Rename buttons follow.</summary>
    internal void RenamingChanged(RenameViewModel list)
    {
        foreach (var other in _lists.Where(l => l != list))
        {
            other.RefreshCommands();
        }
    }
}
