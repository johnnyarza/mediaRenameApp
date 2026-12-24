namespace MediaRenamer.Core.Renaming;

/// <summary>
/// Finds the sidecar files of videos: files in the same folder named like the video, with a sidecar extension
/// ("Show.S01E01.mkv" → "Show.S01E01.srt", "Show.S01E01.en.forced.srt", "Show.S01E01.nfo").
/// </summary>
public static class SidecarFinder
{
    /// <summary>
    /// Returns every video in <paramref name="videoPaths"/> with its sidecar files (an empty list when it has none).
    /// Each folder is read once. When two videos' names both fit ("Show.S01E01" and "Show.S01E01.v2"), a sidecar
    /// goes to the longer one. Folders that can't be read give no sidecars.
    /// </summary>
    /// <param name="videoExtensions">Used to find the other videos of the folder, so their sidecars aren't taken.</param>
    public static IReadOnlyDictionary<string, IReadOnlyList<SidecarFile>> FindAll(
        IEnumerable<string> videoPaths,
        IReadOnlySet<string> sidecarExtensions,
        IReadOnlySet<string> videoExtensions)
    {
        var comparer = StringComparer.OrdinalIgnoreCase;
        var result = new Dictionary<string, IReadOnlyList<SidecarFile>>(comparer);

        foreach (var folder in videoPaths.Distinct(comparer).GroupBy(p => Path.GetDirectoryName(p) ?? string.Empty, comparer))
        {
            var byStem = Find(folder.Key, folder, sidecarExtensions, videoExtensions);
            foreach (var video in folder)
            {
                result[video] = byStem.TryGetValue(Path.GetFileNameWithoutExtension(video), out var found) ? found : [];
            }
        }

        return result;
    }

    /// <returns>The sidecars of one folder, keyed by the name (without extension) of the video they belong to.</returns>
    private static Dictionary<string, List<SidecarFile>> Find(
        string folder,
        IEnumerable<string> videos,
        IReadOnlySet<string> sidecarExtensions,
        IReadOnlySet<string> videoExtensions)
    {
        var byStem = new Dictionary<string, List<SidecarFile>>(StringComparer.OrdinalIgnoreCase);
        string[] files;
        try
        {
            files = Directory.GetFiles(folder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return byStem;
        }

        var stems = files.Where(f => videoExtensions.Contains(Path.GetExtension(f)))
            .Concat(videos)
            .Select(Path.GetFileNameWithoutExtension)
            .OfType<string>()
            .Where(s => s.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var file in files.Where(f => sidecarExtensions.Contains(Path.GetExtension(f))))
        {
            var name = Path.GetFileName(file);
            var owner = stems
                .Where(s => name.Length > s.Length && name.StartsWith(s, StringComparison.OrdinalIgnoreCase) && name[s.Length] == '.')
                .MaxBy(s => s.Length);
            if (owner is null)
            {
                continue;
            }

            if (!byStem.TryGetValue(owner, out var list))
            {
                byStem[owner] = list = [];
            }

            list.Add(new SidecarFile(file, name[owner.Length..]));
        }

        foreach (var list in byStem.Values)
        {
            list.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.Suffix, b.Suffix));
        }

        return byStem;
    }
}
