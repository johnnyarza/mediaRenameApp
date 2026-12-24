namespace MediaRenamer.Core.Planning;

/// <summary>
/// Finds files that can't get their new name: two files in the batch with the same new path, or a
/// different file already on disk with that name. Windows names ignore case, so neither does this.
/// </summary>
public static class ConflictFinder
{
    /// <param name="items">The files that will be renamed (excluded files left out).</param>
    /// <param name="fileExists">Checks the disk; a parameter so tests don't need real files.</param>
    /// <returns>For each conflicting item (by index), the message to show.</returns>
    public static IReadOnlyDictionary<int, string> Find(IReadOnlyList<PlannedRename> items, Func<string, bool> fileExists)
    {
        var conflicts = new Dictionary<int, string>();
        var comparer = StringComparer.OrdinalIgnoreCase;

        foreach (var group in items.Select((item, index) => (item, index)).GroupBy(x => x.item.TargetPath, comparer))
        {
            if (group.Count() < 2)
            {
                continue;
            }

            foreach (var (item, index) in group)
            {
                var other = group.First(x => x.index != index).item;
                conflicts[index] = $"Same new name as {Path.GetFileName(other.SourcePath)}. Keep one of them.";
            }
        }

        // A file already at the target is fine when it is itself part of the batch (it will move out of the way),
        // or when it is the same file (a case-only rename like "pilot.mkv" → "Pilot.mkv").
        var sources = new HashSet<string>(items.Select(i => i.SourcePath), comparer);
        for (var index = 0; index < items.Count; index++)
        {
            var item = items[index];
            if (!conflicts.ContainsKey(index) && !sources.Contains(item.TargetPath) && fileExists(item.TargetPath))
            {
                conflicts[index] = "A file with this name already exists in the folder.";
            }
        }

        return conflicts;
    }
}
